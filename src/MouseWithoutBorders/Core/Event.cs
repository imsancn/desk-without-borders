// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

using MouseWithoutBorders.Class;

// <summary>
//     Keyboard/Mouse hook callback implementation.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
namespace MouseWithoutBorders.Core;

internal static class Event
{
#pragma warning disable SA1307 // Accessible fields should begin with upper-case names
    internal static ulong inputEventCount;
    internal static ulong invalidPackageCount;
#pragma warning restore SA1307
    internal const int MOVE_MOUSE_RELATIVE = 100000;

    static Event()
    {
    }

    internal static ulong InvalidPackageCount
    {
        get => Event.invalidPackageCount;
        set => Event.invalidPackageCount = value;
    }

    internal static ulong InputEventCount
    {
        get => Event.inputEventCount;
        set => Event.inputEventCount = value;
    }

    internal static ulong RealInputEventCount
    {
        get;
        set;
    }

    private static Point actualLastPos;
#pragma warning disable SA1307 // Accessible fields should begin with upper-case names
    internal static int myLastX;
    internal static int myLastY;
#pragma warning restore SA1307

    [SuppressMessage("Microsoft.Maintainability", "CA1502:AvoidExcessiveComplexity", Justification = "Dotnet port with style preservation")]
    internal static void MouseEvent(MOUSEDATA e, int dx, int dy)
    {
        try
        {
            Common.PaintCount = 0;

            InputSettings input = Setting.Values.Input;
            ID target = Common.DesMachineID;
            if (IsSwitchingByMouseEnabled(input) && Common.Sk != null &&
                (target == Common.MachineID || !input.MoveMouseRelatively) && e.dwFlags == WM.WM_MOUSEMOVE)
            {
                Point p = MachineStuff.MoveToMyNeighbourIfNeeded(e.X, e.Y, target, input, out ID next);
                if (!p.IsEmpty && Common.IsEasyMouseSwitchAllowed(input) && TrySwitch(next, p, byMouse: true))
                {
                    if (target == Common.MachineID)
                    {
                        myLastX = e.X;
                        myLastY = e.Y;
                    }

                    // The switch has already queued its own absolute position.
                    return;
                }
            }

            if (target != Common.MachineID && target == Common.DesMachineID)
            {
                bool relative = input.MoveMouseRelatively && target != ID.ALL && e.dwFlags == WM.WM_MOUSEMOVE;
                if (relative && dx == 0 && dy == 0)
                {
                    return;
                }

                e.X = relative ? dx : MouseLocation.Normalize(e.X, MachineStuff.primaryScreenBounds.Left, Common.screenWidth);
                e.Y = relative ? dy : MouseLocation.Normalize(e.Y, MachineStuff.primaryScreenBounds.Top, Common.screenHeight);
                Common.SendMessage(new MessagePacket { Des = target, Type = PackageType.Mouse, Md = e },
                    relative ? MoveKind.Relative : MoveKind.Absolute);

                NativeMethods.GetCursorPos(ref actualLastPos);

                if (actualLastPos != Common.LastPos)
                {
                    Logger.LogDebug($"Mouse cursor has moved unexpectedly: Expected: {Common.LastPos}, actual: {actualLastPos}.");
                    Common.LastPos = actualLastPos;
                }
            }

#if SHOW_ON_WINLOGON_EX
            if (RunOnLogonDesktop && e.dwFlags == WM_RBUTTONUP &&
                desMachineID == machineID &&
                e.x > 2 && e.x < 100 && e.y > 2 && e.y < 20)
            {
                DoSomethingInUIThread(delegate()
                {
                    MainForm.HideMenuWhenRunOnLogonDesktop();
                    MainForm.MainMenu.Hide();
                    MainForm.MainMenu.Show(e.x - 5, e.y - 3);
                });
            }
#endif
        }
        catch (Exception ex)
        {
            Logger.Log(ex);
        }
    }

    internal static bool IsSwitchingByMouseEnabled(InputSettings input) =>
        (EasyMouseOption)input.EasyMouse == EasyMouseOption.Enable || InputHook.EasyMouseKeyDown;

    // Only the input thread commits a live switch. Grab the authenticated
    // destination once and never resolve an in-flight anchor to a new socket.
    internal static bool TrySwitch(ID target, Point position, bool byMouse)
    {
        ID previous = Common.DesMachineID;
        long now = Environment.TickCount64;
        if (target is ID.NONE or ID.ALL || (byMouse &&
            (previous == ID.ALL || target == previous || now - Interlocked.Read(ref MachineStuff.lastJump) < ScreenNavigation.SwitchDelayMs)))
        {
            return false;
        }

        SocketStuff owner = Common.Sk;
        TcpSk destination = owner?.FindRoute(target);
        if (target != Common.MachineID && destination == null)
        {
            return false;
        }

        Interlocked.Exchange(ref MachineStuff.lastJump, now);
        MachineStuff.NewDesMachineID = target;
        if (byMouse)
        {
            Clipboard.HasSwitchedMachineSinceLastCopy = true;
            // ExplorerDragDrop deliberately uses the new target as Src while
            // Des still points to the machine that owns the drag.
            if (target == DragDrop.DragMachine)
            {
                DragDrop.DragDropStep11();
            }
            else if (!DragDrop.IsDragging && !DragDrop.IsDropping)
            {
                if (DragDrop.MouseDown && !Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                {
                    DragDrop.DragDropStep02();
                }
            }
            else if (DragDrop.DragMachine != (ID)1)
            {
                DragDrop.ChangeDropMachine();
            }
        }

        if (previous != Common.MachineID && previous != target)
        {
            Common.SendPackage(previous, PackageType.HideMouse);
        }

        ControlSession session = Common.SelectControl(target, destination);
        var location = new MouseLocation(target, session.Generation, position, Pixels: !byMouse);
        if (target != Common.MachineID)
        {
            Common.Hook?.SetRemoteLocation(location);
            MessagePacket anchor = location.Anchor(MachineStuff.PrimaryScreenBounds);
            anchor.Src = Common.MachineID;
            if (!ReferenceEquals(owner, Common.Sk) || !destination.Available ||
                !destination.Sender.EnqueueSwitch(anchor, location.Generation, notifyClipboard: byMouse))
            {
                ReturnToLocal();
                return false;
            }

            destination.Peer.MarkInput();
        }
        else if (byMouse)
        {
            Clipboard.PullPending(nameof(TrySwitch));
        }

        MachineStuff.PublishLocation(location);
        if (byMouse)
        {
            Interlocked.Increment(ref Common.switchCount);
        }

        return true;
    }

    internal static void ReturnToLocal()
    {
        MachineStuff.NewDesMachineID = Common.DesMachineID = Common.MachineID;
        MachineStuff.PublishLocation(new MouseLocation(Common.MachineID, Common.ControlGeneration,
            new Point(myLastX, myLastY), Pixels: true));
    }

    internal static void SaveSwitchCount()
    {
        if (Common.SwitchCount > 0)
        {
            _ = Task.Run(() =>
            {
                Setting.Values.SwitchCount += Common.SwitchCount;
                _ = Interlocked.Exchange(ref Common.switchCount, 0);
            });
        }
    }

    internal static void KeybdEvent(KEYBDDATA e)
    {
        try
        {
            Common.PaintCount = 0;
            ID target = Common.DesMachineID;
            if (target != Common.MachineID)
            {
                Common.SendMessage(new MessagePacket
                {
                    Des = target,
                    Type = PackageType.Keyboard,
                    DateTime = Common.GetTick(),
                    Kd = e,
                });
            }
        }
        catch (Exception ex)
        {
            Logger.Log(ex);
        }
    }
}
