// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

// <summary>
//     Keyboard/Mouse simulation.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading.Tasks;
using System.Windows.Forms;

using Microsoft.PowerToys.Settings.UI.Library;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using Windows.UI.Input.Preview.Injection;

using static MouseWithoutBorders.Class.NativeMethods;

[module: SuppressMessage("Microsoft.Portability", "CA1901:PInvokeDeclarationsShouldBePortable", Scope = "member", Target = "MouseWithoutBorders.InputSimulation.#keybd_event(System.Byte,System.Byte,System.UInt32,System.Int32)", MessageId = "3", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.InputSimulation.#InputProcessKeyEx(System.Int32,System.Int32,System.Boolean&)", MessageId = "MouseWithoutBorders.NativeMethods.LockWorkStation", Justification = "Dotnet port with style preservation")]

namespace MouseWithoutBorders.Class
{
    internal class InputSimulation
    {
        public static InputInjector Injector;
        private static int injectorFailureLogged;
        private static long lastUipiCheckTick;
        private static readonly ConcurrentDictionary<string, long> LastUipiNotifyTickByProcess = new(StringComparer.OrdinalIgnoreCase);

        private InputSimulation()
        {
        }

        // Local-only identifier for our own SendInput events. No wire changes.
        internal const int InjectionMarker = 0x44574201;
        private static readonly System.Threading.Lock WinRtMoveLock = new();
        private static readonly int InputSize = Environment.Is64BitProcess ? Marshal.SizeOf<INPUT64>() : Marshal.SizeOf<INPUT>();

        // The native union is aligned to 8 bytes in a 64-bit process. Pass
        // one struct by address instead of allocating an array per event.
        internal static INPUT64 ToNative64(INPUT input)
        {
            var native = new INPUT64 { type = input.type };
            if (input.type == 1)
            {
                native.ki = input.ki;
            }
            else
            {
                native.mi = input.mi;
            }

            return native;
        }

        internal static bool IsProcessElevated(uint pid, out string processName)
        {
            processName = Loc.T("高权限应用", "Elevated App");
            if (pid == 0 || pid == (uint)Environment.ProcessId)
            {
                return false;
            }

            IntPtr hProcess = IntPtr.Zero;
            IntPtr hToken = IntPtr.Zero;
            try
            {
                hProcess = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hProcess == IntPtr.Zero)
                {
                    int err = Marshal.GetLastWin32Error();
                    return err == 5; // ERROR_ACCESS_DENIED typically means higher privilege / protected process.
                }

                uint maxPath = 260;
                char[] nameBuffer = new char[maxPath];
                if (NativeMethods.QueryFullProcessImageName(hProcess, NativeMethods.QUERY_FULL_PROCESS_NAME_FLAGS.DEFAULT, nameBuffer, ref maxPath) && maxPath > 0)
                {
                    string exeName = Path.GetFileName(new string(nameBuffer, 0, (int)maxPath));
                    if (!string.IsNullOrWhiteSpace(exeName))
                    {
                        processName = exeName;
                    }
                }

                if (!NativeMethods.OpenProcessToken(hProcess, NativeMethods.TOKEN_QUERY, ref hToken))
                {
                    int err = Marshal.GetLastWin32Error();
                    return err == 5;
                }

                if (NativeMethods.GetTokenInformation(
                    hToken,
                    NativeMethods.TOKEN_INFORMATION_CLASS.TokenElevation,
                    out uint tokenElevation,
                    sizeof(uint),
                    out _))
                {
                    return tokenElevation != 0;
                }

                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (hToken != IntPtr.Zero)
                {
                    _ = NativeMethods.CloseHandle(hToken);
                }

                if (hProcess != IntPtr.Zero)
                {
                    _ = NativeMethods.CloseHandle(hProcess);
                }
            }
        }

        private static void DetectAndNotifyUipiBlock()
        {
            if (Program.HasElevatedInputPrivilege())
            {
                return;
            }

            long now = Environment.TickCount64;
            long prevCheck = System.Threading.Interlocked.Read(ref lastUipiCheckTick);
            if (now - prevCheck < 2000)
            {
                return;
            }

            if (System.Threading.Interlocked.CompareExchange(ref lastUipiCheckTick, now, prevCheck) != prevCheck)
            {
                return;
            }

            try
            {
                System.Drawing.Point cursorPos = default;
                if (!NativeMethods.GetCursorPos(ref cursorPos))
                {
                    return;
                }

                IntPtr targetHwnd = NativeMethods.WindowFromPoint(new NativeMethods.POINT { x = cursorPos.X, y = cursorPos.Y });
                if (targetHwnd == IntPtr.Zero)
                {
                    return;
                }

                _ = NativeMethods.GetWindowThreadProcessId(targetHwnd, out uint pid);
                if (pid == 0 || pid == (uint)Environment.ProcessId)
                {
                    return;
                }

                if (!IsProcessElevated(pid, out string targetName))
                {
                    return;
                }

                if (LastUipiNotifyTickByProcess.TryGetValue(targetName, out long lastNotified) && now - lastNotified < 180_000)
                {
                    return;
                }

                LastUipiNotifyTickByProcess[targetName] = now;
                Logger.Log($"UIPI blocked remote input to elevated window: {targetName} (PID={pid}).");
                Common.ShowToolTip(
                    Loc.F(
                        "目标窗口「{0}」正以管理员权限运行，当前普通权限无法点击或按键。\r\n请右键系统托盘中的桌无界图标，选择「以管理员身份重启」。",
                        "Target window \"{0}\" is running as administrator, so standard privileges cannot send clicks or keys.\r\nRight-click the DWB tray icon and choose \"Restart as Administrator\".",
                        targetName),
                    12000,
                    ToolTipIcon.Warning,
                    showBalloonTip: true,
                    forceEvenIfHidingOldUI: true);
            }
            catch (Exception ex)
            {
                Logger.LogDebug($"DetectAndNotifyUipiBlock failed: {ex.Message}");
            }
        }

        internal static InjectedInputMouseInfo MouseInputToInjectedInputMouseInfo(MOUSEINPUT mouseInput)
        {
            var injectedInput = new InjectedInputMouseInfo();

            injectedInput.DeltaX = mouseInput.dx;
            injectedInput.DeltaY = mouseInput.dy;
            injectedInput.MouseData = (uint)mouseInput.mouseData;
            injectedInput.MouseOptions = (InjectedInputMouseOptions)mouseInput.dwFlags;
            injectedInput.TimeOffsetInMilliseconds = (uint)mouseInput.time;

            return injectedInput;
        }

        internal static void MarkInjected(ref INPUT input)
        {
            if (input.type == 1)
            {
                input.ki.dwExtraInfo = InjectionMarker;
            }
            else
            {
                input.mi.dwExtraInfo = InjectionMarker;
            }
        }

        private static uint Inject(INPUT input)
        {
            Common.PaintCount = 0;
            // WinRT has no dwExtraInfo. Only this optional move path needs
            // serialization. A hook callback must never wait for an injector
            // that can itself be waiting for the hook thread to run.
            if (input.type == 0 && (input.mi.dwFlags & (int)MOUSEEVENTF.MOVE) != 0 &&
                NativeMethods.InjectMouseInputAvailable && Injector != null &&
                Environment.CurrentManagedThreadId != Common.InputCallbackThreadID)
            {
                lock (WinRtMoveLock)
                {
                    try
                    {
                        var motion = MouseInputToInjectedInputMouseInfo(input.mi);
                        InputHook.ExpectWinRtMove();
                        Injector.InjectMouseInput(new[] { motion });
                        return 1;
                    }
                    catch (Exception ex)
                    {
                        InputHook.CancelWinRtMove();
                        if (System.Threading.Interlocked.Exchange(ref injectorFailureLogged, 1) == 0)
                        {
                            Logger.Log($"InjectMouseInput failed, falling back to SendInput. {ex.Message}");
                        }

                        NativeMethods.InjectMouseInputAvailable = false;
                    }
                }
            }

            MarkInjected(ref input);
            if (Environment.Is64BitProcess)
            {
                var native = ToNative64(input);
                return NativeMethods.SendInput64(1, in native, InputSize);
            }

            return NativeMethods.SendInput(1, in input, InputSize);
        }

        internal static bool SendKey(KEYBDDATA kd)
        {
            bool sent = false;
            NativeMethods.KEYEVENTF dwFlags = NativeMethods.KEYEVENTF.KEYDOWN;
            uint scanCode = 0;

            // http://msdn.microsoft.com/en-us/library/ms644967(VS.85).aspx
            if ((kd.dwFlags & (int)WM.LLKHF.UP) == (int)WM.LLKHF.UP)
            {
                dwFlags = NativeMethods.KEYEVENTF.KEYUP;
            }

            if ((kd.dwFlags & (int)WM.LLKHF.EXTENDED) == (int)WM.LLKHF.EXTENDED)
            {
                dwFlags |= NativeMethods.KEYEVENTF.EXTENDEDKEY;
            }

            scanCode = NativeMethods.MapVirtualKey((uint)kd.wVk, 0);

            InputProcessKeyEx(kd.wVk, kd.dwFlags, out bool eatKey);

            if (!eatKey)
            {
#if !USING_keybd_event
                // #if USING_SendInput
                NativeMethods.INPUT structInput;
                structInput = default;
                structInput.type = 1;
                structInput.ki.wScan = (short)scanCode;
                structInput.ki.time = 0;
                structInput.ki.wVk = (short)kd.wVk;
                structInput.ki.dwFlags = (int)dwFlags;
                sent = Inject(structInput) != 0;
#else
                keybd_event((byte)kd.wVk, (byte)scanCode, (UInt32)dwFlags, InjectionMarker);
                sent = true;
#endif
            }

            return sent;
        }

        // The wire coordinates cover the virtual desktop. The injector uses
        // primary-screen units. Keep the existing rounding, including negative
        // monitor origins, but promote before multiplying a wide desktop.
        internal static int ScaleCoordinate(int value, int origin, int end, int primarySize)
        {
            long size = Math.Max(1, primarySize);
            long extent = ((long)end - origin) * 65535 / size;
            return (int)(((long)value * extent / 65535) + ((long)origin * 65535 / size));
        }

        private static INPUT DesktopInput(int x, int y)
        {
            MyRectangle bounds = MachineStuff.DesktopBounds;
            INPUT input = default;
            input.mi.dx = ScaleCoordinate(x, bounds.Left, bounds.Right, Common.ScreenWidth);
            input.mi.dy = ScaleCoordinate(y, bounds.Top, bounds.Bottom, Common.ScreenHeight);
            return input;
        }

        private static INPUT MoveInput(in MOUSEDATA move, bool relative)
        {
            INPUT input = relative ? default : DesktopInput(move.X, move.Y);
            if (relative)
            {
                input.mi.dx = ReceivedMouseMoves.Decode(move.X);
                input.mi.dy = ReceivedMouseMoves.Decode(move.Y);
            }

            input.mi.dwFlags = (int)(relative ? MOUSEEVENTF.MOVE : MOUSEEVENTF.MOVE | MOUSEEVENTF.ABSOLUTE);
            MarkInjected(ref input);
            return input;
        }

        internal static INPUT64 MoveInput64(in MOUSEDATA move, bool relative) =>
            ToNative64(MoveInput(move, relative));

        // Keep every delta as a distinct INPUT. Summing them changes pointer
        // acceleration. Prefer the WinRT injector when available with counted
        // echo tracking, and fall back to marked SendInput batches otherwise.
        internal static unsafe int SendMoveBatch(ReadOnlySpan<MOUSEDATA> moves, bool relative)
        {
            if (moves.Length is < 2 or > ReceivedMouseMoves.RelativeCapacity)
            {
                return 0;
            }

            if (NativeMethods.InjectMouseInputAvailable && Injector != null &&
                Environment.CurrentManagedThreadId != Common.InputCallbackThreadID)
            {
                lock (WinRtMoveLock)
                {
                    if (NativeMethods.InjectMouseInputAvailable && Injector != null)
                    {
                        var batch = new InjectedInputMouseInfo[moves.Length];
                        for (int i = 0; i < moves.Length; i++)
                        {
                            batch[i] = MouseInputToInjectedInputMouseInfo(MoveInput(moves[i], relative).mi);
                        }

                        try
                        {
                            Common.PaintCount = 0;
                            InputHook.ExpectWinRtMove(moves.Length);
                            Injector.InjectMouseInput(batch);
                            return moves.Length;
                        }
                        catch (Exception ex)
                        {
                            InputHook.CancelWinRtMove(moves.Length);
                            if (System.Threading.Interlocked.Exchange(ref injectorFailureLogged, 1) == 0)
                            {
                                Logger.Log($"InjectMouseInput batch failed, falling back to SendInput. {ex.Message}");
                            }

                            NativeMethods.InjectMouseInputAvailable = false;
                        }
                    }
                }
            }

            if (!Environment.Is64BitProcess)
            {
                return 0;
            }

            INPUT64* native = stackalloc INPUT64[moves.Length];
            for (int i = 0; i < moves.Length; i++)
            {
                native[i] = MoveInput64(moves[i], relative);
            }

            Common.PaintCount = 0;
            return (int)NativeMethods.SendInputBatch64((uint)moves.Length, native, InputSize);
        }

        // Md.X, Md.Y is from 0 to 65535
        internal static uint SendMouse(MOUSEDATA md)
        {
            INPUT mouse_input = DesktopInput(md.X, md.Y);
            mouse_input.mi.mouseData = md.WheelDelta;

            if (md.dwFlags != WM.WM_MOUSEMOVE)
            {
                Logger.LogDebug($"InputSimulation.SendMouse: x = {md.X}, y = {md.Y}, WheelDelta = {md.WheelDelta}, dwFlags = {md.dwFlags}.");
            }

            switch (md.dwFlags)
            {
                case WM.WM_MOUSEMOVE:
                    mouse_input.mi.dwFlags |= (int)(NativeMethods.MOUSEEVENTF.MOVE | NativeMethods.MOUSEEVENTF.ABSOLUTE);
                    break;
                case WM.WM_LBUTTONDOWN:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.LEFTDOWN;
                    break;
                case WM.WM_LBUTTONUP:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.LEFTUP;
                    break;
                case WM.WM_RBUTTONDOWN:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.RIGHTDOWN;
                    break;
                case WM.WM_RBUTTONUP:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.RIGHTUP;
                    break;
                case WM.WM_MBUTTONDOWN:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.MIDDLEDOWN;
                    break;
                case WM.WM_MBUTTONUP:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.MIDDLEUP;
                    break;
                case WM.WM_MOUSEWHEEL:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.WHEEL;
                    break;
                case WM.WM_MOUSEHWHEEL:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.HWHEEL;
                    break;
                case WM.WM_XBUTTONUP:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.XUP;
                    break;
                case WM.WM_XBUTTONDOWN:
                    mouse_input.mi.dwFlags |= (int)NativeMethods.MOUSEEVENTF.XDOWN;
                    break;

                default:
                    break;
            }

            uint rv = Inject(mouse_input);

            if (md.dwFlags is WM.WM_LBUTTONDOWN or WM.WM_RBUTTONDOWN or WM.WM_MBUTTONDOWN)
            {
                DetectAndNotifyUipiBlock();
            }

            if (Common.MainFormVisible && !DragDrop.IsDropping)
            {
                Helper.MainFormDot();
            }

            return rv;
        }

        internal static void MoveMouseEx(int x, int y)
        {
            INPUT mouse_input = DesktopInput(x, y);
            Logger.LogDebug($"InputSimulation.MoveMouseEx: x = {x}, y = {y}.");

            mouse_input.mi.dwFlags |= (int)(NativeMethods.MOUSEEVENTF.MOVE | NativeMethods.MOUSEEVENTF.ABSOLUTE);

            _ = Inject(mouse_input);
        }

        // x, y is in pixel
        internal static void MoveMouse(int x, int y)
        {
            // Common.Log("Mouse move: " + x.ToString(CultureInfo.CurrentCulture) + "," + y.ToString(CultureInfo.CurrentCulture));
            NativeMethods.INPUT mouse_input = default;
            mouse_input.type = 0;
            mouse_input.mi.dx = (int)((long)x * 65535 / Math.Max(1, Common.ScreenWidth));
            mouse_input.mi.dy = (int)((long)y * 65535 / Math.Max(1, Common.ScreenHeight));
            mouse_input.mi.mouseData = 0;
            mouse_input.mi.dwFlags = (int)(NativeMethods.MOUSEEVENTF.MOVE | NativeMethods.MOUSEEVENTF.ABSOLUTE);

            Logger.LogDebug($"InputSimulation.MoveMouse: x = {x}, y = {y}.");
            _ = Inject(mouse_input);
        }

        // dx, dy is in pixel, relative
        internal static void MoveMouseRelative(int dx, int dy)
        {
            NativeMethods.INPUT mouse_input = default;
            mouse_input.type = 0;
            mouse_input.mi.dx = dx; // *65535 / Common.ScreenWidth;
            mouse_input.mi.dy = dy; // *65535 / Common.ScreenHeight;
            mouse_input.mi.mouseData = 0;
            mouse_input.mi.dwFlags = (int)NativeMethods.MOUSEEVENTF.MOVE;

            _ = Inject(mouse_input);
        }

        internal static void MouseUp()
        {
            NativeMethods.INPUT input = default;
            input.mi.dwFlags = (int)NativeMethods.MOUSEEVENTF.LEFTUP;
            _ = Inject(input);
            Logger.LogDebug("MouseUp() called");
        }

        internal static void MouseClickDotForm(int x, int y)
        {
            _ = Task.Run(() =>
            {
                MoveMouse(x, y);
                NativeMethods.INPUT input = default;
                input.mi.dwFlags = (int)NativeMethods.MOUSEEVENTF.LEFTDOWN;
                _ = Inject(input);
                input.mi.dwFlags = (int)NativeMethods.MOUSEEVENTF.LEFTUP;
                _ = Inject(input);
                Logger.LogDebug("MouseClick() called");
            });
        }

        private static bool winDown;
        private static bool ctrlDown;
        private static bool altDown;
        private static bool shiftDown;
        internal static readonly string[] Args = new string[] { "CAD" };

        private static void ResetModifiersState(InputShortcut matchingHotkey)
        {
            ctrlDown = ctrlDown && matchingHotkey.Ctrl;
            altDown = altDown && matchingHotkey.Alt;
            shiftDown = shiftDown && matchingHotkey.Shift;
            winDown = winDown && matchingHotkey.Win;
        }

        private static void InputProcessKeyEx(int vkCode, int flags, out bool eatKey)
        {
            eatKey = false;

            if ((flags & (int)WM.LLKHF.UP) == (int)WM.LLKHF.UP)
            {
                switch ((VK)vkCode)
                {
                    case VK.LWIN:
                    case VK.RWIN:
                        winDown = false;
                        break;

                    case VK.LCONTROL:
                    case VK.RCONTROL:
                        ctrlDown = false;
                        break;

                    case VK.LMENU:
                    case VK.RMENU:
                        altDown = false;
                        break;

                    case VK.LSHIFT:
                    case VK.RSHIFT:
                        shiftDown = false;
                        break;

                    default:
                        break;
                }
            }
            else
            {
                InputShortcut lockShortcut = Setting.Values.Input.HotKeyLockMachine;
                if (lockShortcut.Matches(vkCode, winDown, ctrlDown, altDown, shiftDown))
                {
                    if (!Common.RunOnLogonDesktop
                        && !Common.RunOnScrSaverDesktop)
                    {
                        ResetModifiersState(lockShortcut);
                        eatKey = true;
                        InitAndCleanup.ReleaseAllKeys();
                        _ = NativeMethods.LockWorkStation();
                    }
                }

                switch ((VK)vkCode)
                {
                    case VK.LWIN:
                    case VK.RWIN:
                        winDown = true;
                        break;

                    case VK.LCONTROL:
                    case VK.RCONTROL:
                        ctrlDown = true;
                        break;

                    case VK.LMENU:
                    case VK.RMENU:
                        altDown = true;
                        break;

                    case VK.LSHIFT:
                    case VK.RSHIFT:
                        shiftDown = true;
                        break;

                    case VK.DELETE:
                        if (ctrlDown && altDown)
                        {
                            ctrlDown = altDown = false;
                            eatKey = true;
                            InitAndCleanup.ReleaseAllKeys();
                        }

                        break;

                    case (VK)'L':
                        if (winDown)
                        {
                            winDown = false;
                            eatKey = true;
                            InitAndCleanup.ReleaseAllKeys();
                            uint rv = NativeMethods.LockWorkStation();
                            Logger.LogDebug("LockWorkStation returned " + rv.ToString(CultureInfo.CurrentCulture));
                        }

                        break;

                    case VK.END:
                        if (ctrlDown && altDown)
                        {
                            ctrlDown = altDown = false;
                            new ServiceController("DWB.Service").Start(Args);
                        }

                        break;

                    default:
                        break;
                }
            }
        }

        internal static void ResetSystemKeyFlags()
        {
            ctrlDown = winDown = altDown = false;
        }
    }
}
