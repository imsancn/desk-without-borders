// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using MouseWithoutBorders.Class;

// <summary>
//     Back-end thread for the socket.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
namespace MouseWithoutBorders.Core;

internal static class Receiver
{
#pragma warning disable SA1307 // Accessible fields should begin with upper-case letter
    internal static long processedPackageCount;
    internal static long skippedPackageCount;
#pragma warning restore SA1307

    private static long JustGotAKey { get; set; }

    private static bool PreProcess(DATA package, PeerSession peer)
    {
        if (package.Type == PackageType.Invalid)
        {
            if ((Event.InvalidPackageCount % 100) == 0)
            {
                Common.ShowToolTip(Localization.Loc.T("收到无效的数据包！", "Invalid package received!"), 1000, ToolTipIcon.Warning, false);
            }

            Event.InvalidPackageCount++;
            Logger.Log("Invalid packages received!");
            return false;
        }
        else if (package.Type == 0)
        {
            Logger.Log("Got an unknown package!");
            return false;
        }
        if (!peer.Accept(in package.Packet, Environment.TickCount64))
        {
            Interlocked.Increment(ref skippedPackageCount);
            return false;
        }

        Interlocked.Increment(ref processedPackageCount);
        return true;
    }

    private static readonly InputState Injected = new();

    private static bool Inject(MessagePacket packet) => packet.Type == PackageType.Keyboard
        ? InputSimulation.SendKey(packet.Kd)
        : InputSimulation.SendMouse(packet.Md) != 0;

    internal static void Disconnected(TcpSk tcp) => Injected.Release(tcp, wholePeer: false, Inject);

    internal static void FinishExplorerDrag(long generation) => Injected.EndExplorerDrag(generation, Inject);

    private static async Task ExpireExplorerDrag(Action release)
    {
        // The helper normally completes first. A missing helper or a canceled
        // check must not leave the remote left button pressed indefinitely.
        await Task.Delay(1000).ConfigureAwait(false);
        try
        {
            release();
        }
        catch (Exception error)
        {
            Logger.Log(error);
        }
    }

    // Only the main reader consumes the stream. A clipboard fragment is
    // connection-local, while a complete End shares the peer dedup window.
    internal static bool AcceptMessage(DATA package, TcpSk tcp, bool allowClipboard, Func<MemoryStream, bool, long, Task> commit)
    {
        if (package.Type is PackageType.ClipboardText or PackageType.ClipboardImage)
        {
            if (allowClipboard)
            {
                tcp.ClipboardFragments.Append(in package.Packet, Environment.TickCount64, Clipboard.Revision);
            }

            return false;
        }

        if (package.Type == PackageType.ClipboardDataEnd)
        {
            long revision = Clipboard.Revision;
            using var content = tcp.ClipboardFragments.Complete(Environment.TickCount64, revision, out bool image);
            if (content != null && allowClipboard && PreProcess(package, tcp.Peer))
            {
                tcp.Peer.TrackClipboardWrite(commit(content, image, revision));
            }

            return false;
        }

        if (!PreProcess(package, tcp.Peer))
        {
            return false;
        }

        if (package.Type == PackageType.Keyboard && (Keys)package.Kd.wVk is Keys.V or Keys.Insert &&
            (package.Kd.dwFlags & (int)WM.LLKHF.UP) == 0 && !tcp.Peer.WaitForPaste())
        {
            Logger.Log("Timed out waiting for the clipboard UI before a possible paste.");
        }

        return true;
    }

    private static bool CanBatchMoves => !DragDrop.IsDragging && !DragDrop.IsDropping && !DragDrop.MouseDown &&
        Common.DesMachineID == Common.MachineID && Injected.CanBatchMoves;

    internal static void ProcessMoves(ReadOnlySpan<DATA> packets, TcpSk tcp, SocketStuff connection)
    {
        if (packets.IsEmpty || !tcp.Available || connection.ConnectionLifetime.IsCancellationRequested)
        {
            return;
        }

        int minimum = ReceivedMouseMoves.Relative(packets[0].Md)
            ? ReceivedMouseMoves.RelativeMinimum
            : ReceivedMouseMoves.AbsoluteMinimum;
        if (packets.Length < minimum || !CanBatchMoves || packets[0].Des != Common.MachineID)
        {
            foreach (DATA packet in packets)
            {
                if (!tcp.Available || connection.ConnectionLifetime.IsCancellationRequested)
                {
                    return;
                }

                ProcessPackage(packet, tcp, connection);
            }

            return;
        }

        Span<MOUSEDATA> moves = stackalloc MOUSEDATA[ReceivedMouseMoves.Capacity];
        int count = AcceptMoves(packets, tcp.Peer, moves);
        if (count > 0)
        {
            Interlocked.Add(ref Package.PackageReceived.Mouse, (ulong)count);
            tcp.Peer.MarkInput();
            ApplyMoves(moves[..count], tcp, connection);
        }
    }

    internal static int AcceptMoves(ReadOnlySpan<DATA> packets, PeerSession peer, Span<MOUSEDATA> moves)
    {
        int count = 0;
        foreach (DATA packet in packets)
        {
            if (PreProcess(packet, peer))
            {
                moves[count++] = packet.Md;
            }
        }

        return count;
    }

    private static int SubmitMoves(ReadOnlySpan<MOUSEDATA> moves, bool relative)
    {
        int sent;
        if (moves.Length > 1)
        {
            sent = InputSimulation.SendMoveBatch(moves, relative);
        }
        else if (relative)
        {
            InputSimulation.MoveMouseRelative(ReceivedMouseMoves.Decode(moves[0].X), ReceivedMouseMoves.Decode(moves[0].Y));
            sent = 1;
        }
        else
        {
            // SendMouse already handles the main form dot.
            return (int)InputSimulation.SendMouse(moves[0]);
        }

        if (sent > 0 && Common.MainFormVisible && !DragDrop.IsDropping)
        {
            Helper.MainFormDot();
        }

        return sent;
    }

    private static void ApplyMoves(ReadOnlySpan<MOUSEDATA> moves, TcpSk tcp, SocketStuff connection)
    {
        var pending = new ReceivedMouseMoves.Pending(moves);
        Point cursor = default;
        if (pending.Batch && pending.IsRelative && !NativeMethods.GetCursorPos(ref cursor))
        {
            pending.Batch = false;
        }

        while (!pending.IsEmpty && tcp.Available && !connection.ConnectionLifetime.IsCancellationRequested)
        {
            bool measure = PerformanceDiagnostics.Enabled;
            long start = measure ? Stopwatch.GetTimestamp() : 0;
            if (pending.Batch && !CanBatchMoves)
            {
                pending.Batch = false;
            }

            int sent = pending.SubmitNext(cursor, MachineStuff.DesktopBounds, SubmitMoves, out bool fallback);
            if (!NativeMethods.GetCursorPos(ref cursor))
            {
                pending.Batch = false;
            }
            else
            {
                if (pending.IsRelative)
                {
                    Point p = MachineStuff.MoveToMyNeighbourIfNeeded(
                        cursor.X, cursor.Y, Common.MachineID, Setting.Values.Input, out ID next, remoteRequest: true);
                    if (!p.IsEmpty)
                    {
                        Clipboard.HasSwitchedMachineSinceLastCopy = true;
                        Common.SendNextMachine(connection, tcp, next, p);
                    }
                }

                Common.LastX = cursor.X;
                Common.LastY = cursor.Y;
                CustomCursor.ShowFakeMouseCursor(cursor.X, cursor.Y);
            }

            DragDrop.DragDropStep09(WM.WM_MOUSEMOVE);
            if (measure)
            {
                PerformanceDiagnostics.RecordReceivedInput(tcp.MachineName, Stopwatch.GetTimestamp() - start, sent, pending.IsRelative, fallback);
            }
        }
    }

    internal static void ProcessPackage(DATA package, TcpSk tcp, SocketStuff connection)
    {
        if ((package.Type & ~(PackageType.MatrixSwapFlag | PackageType.MatrixTwoRowFlag)) == PackageType.Matrix)
        {
            // As with instant clipboard groups, deduplicate the completed
            // update. Two sockets must never contribute half a layout each.
            if (tcp.Matrix.Append(package) is { } names && PreProcess(package, tcp.Peer))
            {
                Interlocked.Add(ref Package.PackageReceived.Matrix, MachineStuff.MAX_MACHINE);
                MachineStuff.UpdateMachineMatrix(names, package.Type);
            }

            return;
        }

        if (!AcceptMessage(package, tcp, !Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop,
            Clipboard.ReceiveInstantClipboard))
        {
            return;
        }

        bool measureInput = PerformanceDiagnostics.Enabled && !package.Packet.IsMove &&
            package.Type is PackageType.Mouse or PackageType.Keyboard;
        long start = measureInput ? Stopwatch.GetTimestamp() : 0;
        switch (package.Type)
        {
            case PackageType.Keyboard:
                Interlocked.Increment(ref Package.PackageReceived.Keyboard);
                if (package.Des == Common.MachineID || package.Des == ID.ALL)
                {
                    tcp.Peer.MarkInput();
                    JustGotAKey = Common.GetTick();

                    // NOTE(@yuyoyuppe): disabled to drop elevation requirement
                    bool nonElevated = Common.RunWithNoAdminRight && false;
                    if (nonElevated && Setting.Values.OneWayControlMode)
                    {
                        if ((package.Kd.dwFlags & (int)WM.LLKHF.UP) == (int)WM.LLKHF.UP)
                        {
                            Helper.ShowOneWayModeMessage();
                        }

                        return;
                    }

                    Injected.Inject(tcp, package.Packet, Inject);
                    if (measureInput)
                    {
                        PerformanceDiagnostics.RecordReceivedInput(tcp.MachineName, Stopwatch.GetTimestamp() - start);
                    }
                }

                break;

            case PackageType.Mouse:
                Interlocked.Increment(ref Package.PackageReceived.Mouse);

                if (package.Des == Common.MachineID || package.Des == ID.ALL)
                {
                    tcp.Peer.MarkInput();
                    if (Common.DesMachineID != Common.MachineID)
                    {
                        RequestLocalControl(connection, tcp);
                    }

                    // NOTE(@yuyoyuppe): disabled to drop elevation requirement
                    bool nonElevated = Common.RunWithNoAdminRight && false;
                    if (nonElevated && Setting.Values.OneWayControlMode && package.Md.dwFlags != WM.WM_MOUSEMOVE)
                    {
                        if (!DragDrop.IsDropping)
                        {
                            if (package.Md.dwFlags is WM.WM_LBUTTONDOWN or WM.WM_RBUTTONDOWN)
                            {
                                Helper.ShowOneWayModeMessage();
                            }
                        }
                        else if (package.Md.dwFlags is WM.WM_LBUTTONUP or WM.WM_RBUTTONUP)
                        {
                            DragDrop.IsDropping = false;
                        }

                        return;
                    }

                    if (package.Packet.IsMove)
                    {
                        ApplyMoves(new ReadOnlySpan<MOUSEDATA>(in package.Md), tcp, connection);
                        return;
                    }

                    Point lastXY = default;
                    if (ReceivedMouseMoves.Relative(package.Md))
                    {
                        _ = NativeMethods.GetCursorPos(ref lastXY);
                        package.Md.X = lastXY.X * 65535 / Common.screenWidth;
                        package.Md.Y = lastXY.Y * 65535 / Common.screenHeight;
                        Injected.Inject(tcp, package.Packet, Inject);
                    }
                    else
                    {
                        Injected.Inject(tcp, package.Packet, Inject);
                        _ = NativeMethods.GetCursorPos(ref lastXY);
                    }

                    if (measureInput)
                    {
                        PerformanceDiagnostics.RecordReceivedInput(tcp.MachineName, Stopwatch.GetTimestamp() - start);
                    }

                    Common.LastX = lastXY.X;
                    Common.LastY = lastXY.Y;
                    CustomCursor.ShowFakeMouseCursor(Common.LastX, Common.LastY);
                }

                DragDrop.DragDropStep01(package.Md.dwFlags, remote: true);
                DragDrop.DragDropStep09(package.Md.dwFlags);
                break;

            case PackageType.NextMachine:
                Logger.LogDebug("PackageType.NextMachine received!");

                ControlSession session = Common.ActiveControl;
                if (package.Src == (ID)tcp.MachineId && package.Des == Common.MachineID && session.IsCurrentPeer(tcp))
                {
                    var position = new Point(package.Md.X, package.Md.Y);
                    ID target = (ID)package.Md.WheelDelta;
                    Common.DoSomethingInTheInputCallbackThread(() =>
                    {
                        if (IsCurrentConnection(connection, tcp, session) && session.IsCurrentPeer(tcp) &&
                            Event.IsSwitchingByMouseEnabled(Setting.Values.Input) &&
                            position.X is >= 0 and <= 65535 && position.Y is >= 0 and <= 65535)
                        {
                            Event.TrySwitch(target, position, byMouse: true);
                        }
                    }, blocking: false);
                }

                break;

            case PackageType.ExplorerDragDrop:
                Interlocked.Increment(ref Package.PackageReceived.ExplorerDragDrop);
                if (package.Des == Common.MachineID && DragDrop.MouseDown)
                {
                    Injected.BeginExplorerDrag(tcp, DragDrop.ValidationGeneration);
                }

                DragDrop.DragDropStep03(package);
                break;

            case PackageType.Heartbeat:
            case PackageType.Heartbeat_ex:
                Interlocked.Increment(ref Package.PackageReceived.Heartbeat);

                Encryption.GeneratedKey = Encryption.GeneratedKey || package.Type == PackageType.Heartbeat_ex;

                if (Encryption.GeneratedKey)
                {
                    Setting.Values.MyKey = Encryption.MyKey;
                    Common.SendPackage(ID.ALL, PackageType.Heartbeat_ex_l2);
                }

                string desMachine = MachineStuff.AddToMachinePool(package);

                if (Setting.Values.FirstRun && !string.IsNullOrEmpty(desMachine))
                {
                    Common.UpdateSetupMachineMatrix(desMachine);
                    MachineStuff.UpdateClientSockets("UpdateSetupMachineMatrix");
                }

                break;

            case PackageType.Heartbeat_ex_l2:
                Encryption.GeneratedKey = true;
                Setting.Values.MyKey = Encryption.MyKey;
                Common.SendPackage(ID.ALL, PackageType.Heartbeat_ex_l3);

                break;

            case PackageType.Heartbeat_ex_l3:
                Encryption.GeneratedKey = true;
                Setting.Values.MyKey = Encryption.MyKey;

                break;

            case PackageType.Awake:
                Interlocked.Increment(ref Package.PackageReceived.Heartbeat);
                _ = MachineStuff.AddToMachinePool(package);
                Common.HumanBeingDetected();
                break;

            case PackageType.Hello:
                Interlocked.Increment(ref Package.PackageReceived.Hello);
                Common.SendHeartBeat();
                string newMachine = MachineStuff.AddToMachinePool(package);
                if (Setting.Values.MachineMatrixString == null)
                {
                    string tip = Localization.Loc.F(
                        "{0} 已发来问候！\r\n请右键系统托盘图标配置设备矩阵。",
                        "{0} is saying Hello!\r\nRight-click the tray icon to set up your machine matrix.",
                        newMachine);
                    Common.ShowToolTip(tip, logText: Logger.MaskName(newMachine) + " saying Hello!");
                }

                break;

            case PackageType.Hi:
                Interlocked.Increment(ref Package.PackageReceived.Hello);
                break;

            case PackageType.ByeBye:
                Interlocked.Increment(ref Package.PackageReceived.ByeBye);
                Common.ProcessByeByeMessage(package, connection, tcp);
                break;

            case PackageType.Clipboard:
                Interlocked.Increment(ref Package.PackageReceived.Clipboard);
                if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop && package.Src == (ID)tcp.MachineId &&
                    (package.Des == Common.MachineID || package.Des == ID.ALL))
                {
                    Clipboard.Announce(tcp.MachineName, connection.ConnectionLifetime);
                    SignalBigClipboardData();
                }

                break;

            case PackageType.MachineSwitched:
                if (package.Des == Common.MachineID && package.Src == (ID)tcp.MachineId)
                {
                    Clipboard.PullPending("PackageType.MachineSwitched");
                }

                break;

            case PackageType.ClipboardCapture:
                Interlocked.Increment(ref Package.PackageReceived.Clipboard);
                if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                {
                    if (package.Des == Common.MachineID || package.Des == ID.ALL)
                    {
                        GetNameOfMachineWithClipboardData(package);
                        Clipboard.GetRemoteClipboard("mspaint," + Clipboard.LastMachineWithClipboardData);
                    }
                }

                break;

            case PackageType.CaptureScreenCommand:
                Interlocked.Increment(ref Package.PackageReceived.Clipboard);
                if (package.Des == Common.MachineID || package.Des == ID.ALL)
                {
                    Common.SendImage(package.Src, Common.CaptureScreen());
                }

                break;

            case PackageType.ClipboardAsk:
                Interlocked.Increment(ref Package.PackageReceived.ClipboardAsk);

                if (package.Des == Common.MachineID && ReferenceEquals(connection, Common.Sk))
                {
                    var owner = connection;
                    string name = package.MachineName;
                    var action = package.PostAction;
                    if (!BulkTransfer.TryStart(nameof(PackageType.ClipboardAsk), owner.ConnectionLifetime, () =>
                    {
                        string remoteMachine = name;
                        using CancellationTokenSource transferCts = action == ClipboardPostAction.Desktop
                            ? CancellationTokenSource.CreateLinkedTokenSource(owner.ConnectionLifetime)
                            : null;
                        CancellationToken effectiveLifetime = transferCts?.Token ?? owner.ConnectionLifetime;
                        using var client = Clipboard.ConnectToRemoteClipboardSocket(remoteMachine, owner, effectiveLifetime);
                        var socket = client.Client;
                        using var registration = effectiveLifetime.Register(static state => ((System.Net.Sockets.Socket)state).Dispose(), socket);
                        bool clientPushData = true;
                        using AuthenticatedStream stream = Clipboard.ShakeHand(ref remoteMachine, socket,
                            isClient: true, ref clientPushData, ref action, owner);
                        if (stream != null && !effectiveLifetime.IsCancellationRequested)
                        {
                            Action cancelAction = transferCts != null
                                ? () =>
                                {
                                    try
                                    {
                                        transferCts.Cancel();
                                    }
                                    catch (ObjectDisposedException)
                                    {
                                    }
                                }
                                : null;
                            owner.SendClipboardData(stream, remoteMachine, action, effectiveLifetime, cancelAction);
                        }
                    }))
                    {
                        Logger.LogDebug("Clipboard push skipped: busy or shutting down.");
                    }
                }

                break;

            case PackageType.ClipboardDragDrop:
                Interlocked.Increment(ref Package.PackageReceived.ClipboardDragDrop);
                DragDrop.DragDropStep08(package);
                break;

            case PackageType.ClipboardDragDropOperation:
                Interlocked.Increment(ref Package.PackageReceived.ClipboardDragDrop);
                DragDrop.DragDropStep08_2(package);
                break;

            case PackageType.ClipboardDragDropEnd:
                Interlocked.Increment(ref Package.PackageReceived.ClipboardDragDropEnd);
                DragDrop.DragDropStep12();
                break;

            case PackageType.HideMouse:
                Clipboard.HasSwitchedMachineSinceLastCopy = true;
                Helper.MainFormDotEx(false);
                Common.HideMouseCursor(true);
                if (Injected.Release(tcp, wholePeer: true, Inject) is { } release)
                {
                    _ = ExpireExplorerDrag(release);
                }

                break;

            default:
                Logger.Log("Invalid package received!");
                break;
        }
    }

    private static long localRequest = -1;

    private static bool IsCurrentConnection(SocketStuff owner, TcpSk tcp, ControlSession session) =>
        ReferenceEquals(Common.Sk, owner) && !owner.ConnectionLifetime.IsCancellationRequested &&
        tcp.Available && ReferenceEquals(Common.ActiveControl, session);

    private static void RequestLocalControl(SocketStuff owner, TcpSk tcp)
    {
        ControlSession session = Common.ActiveControl;
        if (Interlocked.Exchange(ref localRequest, session.Generation) == session.Generation)
        {
            return;
        }

        Common.DoSomethingInTheInputCallbackThread(() =>
        {
            Interlocked.CompareExchange(ref localRequest, -1, session.Generation);
            if (IsCurrentConnection(owner, tcp, session))
            {
                if (session.Target != ID.ALL && session.Target != (ID)tcp.MachineId && session.Destination?.Available == true)
                {
                    Common.SendPackage(session.Target, PackageType.HideMouse);
                }

                MachineStuff.NewDesMachineID = Common.DesMachineID = Common.MachineID;
            }
        }, blocking: false);
    }

    internal static void GetNameOfMachineWithClipboardData(DATA package)
    {
        Clipboard.LastIDWithClipboardData = package.Src;
        List<MachineInf> matchingMachines = MachineStuff.MachinePool.TryFindMachineByID(Clipboard.LastIDWithClipboardData);
        if (matchingMachines.Count >= 1)
        {
            Clipboard.LastMachineWithClipboardData = matchingMachines[0].Name.Trim();
        }

        /*
        lastMachineWithClipboardData =
            Common.GetString(BitConverter.GetBytes(package.machineNameHead));
        lastMachineWithClipboardData +=
            Common.GetString(BitConverter.GetBytes(package.machineNameTail));
        lastMachineWithClipboardData = lastMachineWithClipboardData.Trim();
         * */
    }

    private static void SignalBigClipboardData()
    {
        Logger.LogDebug("SignalBigClipboardData");
        Common.SetToggleIcon(new int[Common.TOGGLE_ICONS_SIZE] { Common.ICON_BIG_CLIPBOARD, -1, Common.ICON_BIG_CLIPBOARD, -1 });
    }
}
