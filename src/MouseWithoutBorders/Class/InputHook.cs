// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

// <summary>
//     Keyboard/Mouse hook callbacks, pre-process before calling to routines in Common.Event.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

using Microsoft.PowerToys.Settings.UI.Library;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;

[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.InputHook.#MouseHookProc(System.Int32,System.Int32,System.IntPtr)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Maintainability", "CA1502:AvoidExcessiveComplexity", Scope = "member", Target = "MouseWithoutBorders.InputHook.#ProcessKeyEx(System.Int32,System.Int32)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Globalization", "CA1300:SpecifyMessageBoxOptions", Scope = "member", Target = "MouseWithoutBorders.InputHook.#Start()", Justification = "Dotnet port with style preservation")]

namespace MouseWithoutBorders.Class
{
    internal class InputHook
    {
        internal delegate void MouseEvHandler(MOUSEDATA e, int dx, int dy);

        internal delegate void KeybdEvHandler(KEYBDDATA e);

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseHookStruct
        {
            internal NativeMethods.POINT Pt;
            internal int Hwnd;
            internal int WHitTestCode;
            internal int DwExtraInfo;
        }

        // http://msdn.microsoft.com/en-us/library/ms644970(VS.85).aspx
        [StructLayout(LayoutKind.Sequential)]
        internal struct MouseLLHookStruct
        {
            internal NativeMethods.POINT Pt;
            internal int MouseData;
            internal int Flags;
            internal int Time;
            internal IntPtr DwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct KeyboardHookStruct
        {
            internal int VkCode;
            internal int ScanCode;
            internal int Flags;
            internal int Time;
            internal IntPtr DwExtraInfo;
        }

        internal event MouseEvHandler MouseEvent;

        internal event KeybdEvHandler KeyboardEvent;

        private int hMouseHook;
        private int hKeyboardHook;
        private int pendingHookMoves;
        private bool usingHookDeltaFallback;
        private static NativeMethods.HookProc mouseHookProcedure;
        private static NativeMethods.HookProc keyboardHookProcedure;

        private static MOUSEDATA hookCallbackMouseData;
        private static KEYBDDATA hookCallbackKeybdData;

        private static bool winDown;
        private static bool altDown;
        private static bool shiftDown;

        // SendInput carries our marker in the event itself. WinRT moves
        // expose no marker, so track a bounded count of pending injected
        // motions with an expiry window. A real click, key, mouse move or
        // differently marked event cannot consume it.
        private const int MaxPendingWinRtMoves = 256;
        private const long WinRtMoveWindowMs = 200;
        private static long winRtMoveState;

        internal static void ExpectWinRtMove(int count = 1)
        {
            if (count <= 0)
            {
                return;
            }

            long now = Environment.TickCount64;
            long deadline = now + WinRtMoveWindowMs;
            while (true)
            {
                long current = Volatile.Read(ref winRtMoveState);
                long currentDeadline = current >>> 16;
                int pending = currentDeadline > now ? (int)(current & 0xFFFF) : 0;
                int nextPending = Math.Min(MaxPendingWinRtMoves, pending + count);
                long next = (deadline << 16) | (uint)nextPending;
                if (Interlocked.CompareExchange(ref winRtMoveState, next, current) == current)
                {
                    return;
                }
            }
        }

        internal static void CancelWinRtMove(int count = 1)
        {
            if (count <= 0)
            {
                return;
            }

            long now = Environment.TickCount64;
            while (true)
            {
                long current = Volatile.Read(ref winRtMoveState);
                if (current == 0)
                {
                    return;
                }

                long currentDeadline = current >>> 16;
                int nextPending = currentDeadline > now ? Math.Max(0, (int)(current & 0xFFFF) - count) : 0;
                long next = nextPending == 0 ? 0 : (currentDeadline << 16) | (uint)nextPending;
                if (Interlocked.CompareExchange(ref winRtMoveState, next, current) == current)
                {
                    return;
                }
            }
        }

        private static bool ConsumeWinRtMove()
        {
            long now = Environment.TickCount64;
            while (true)
            {
                long current = Volatile.Read(ref winRtMoveState);
                if (current == 0)
                {
                    return false;
                }

                long currentDeadline = current >>> 16;
                int pending = (int)(current & 0xFFFF);
                if (pending <= 0 || currentDeadline <= now)
                {
                    if (Interlocked.CompareExchange(ref winRtMoveState, 0, current) == current)
                    {
                        return false;
                    }

                    continue;
                }

                int nextPending = pending - 1;
                long next = nextPending == 0 ? 0 : (currentDeadline << 16) | (uint)nextPending;
                if (Interlocked.CompareExchange(ref winRtMoveState, next, current) == current)
                {
                    return true;
                }
            }
        }

        internal static bool IsOwnMouseInput(in MouseLLHookStruct mouse, int message)
        {
            const int Injected = 1; // LLMHF_INJECTED
            if ((mouse.Flags & Injected) == 0)
            {
                return false;
            }

            return mouse.DwExtraInfo == InputSimulation.InjectionMarker ||
                (message == WM.WM_MOUSEMOVE && mouse.DwExtraInfo == IntPtr.Zero && ConsumeWinRtMove());
        }

        internal static bool IsOwnKeyInput(in KeyboardHookStruct key) =>
            (key.Flags & (int)WM.LLKHF.INJECTED) != 0 && key.DwExtraInfo == InputSimulation.InjectionMarker;

        internal static bool CtrlDown { get; private set; }

        internal static bool EasyMouseKeyDown { get; set; }

        internal static bool RawInputRegistered { get; set; }

        internal InputHook()
        {
            Start();
        }

        ~InputHook()
        {
            Stop();
        }

        internal void Start()
        {
            int le;
            bool er = false;

            // Install Mouse Hook
            mouseHookProcedure = new NativeMethods.HookProc(MouseHookProc);
            hMouseHook = NativeMethods.SetWindowsHookEx(
                WM.WH_MOUSE_LL,
                mouseHookProcedure,
                Marshal.GetHINSTANCE(
                    Assembly.GetExecutingAssembly().GetModules()[0]),
                0);

            if (hMouseHook == 0)
            {
                le = Marshal.GetLastWin32Error();
                Logger.Log("Error installing Mouse hook: " + le.ToString(CultureInfo.CurrentCulture));
                er = true;
                Stop();
            }

            // Install Keyboard Hook
            keyboardHookProcedure = new NativeMethods.HookProc(KeyboardHookProc);
            hKeyboardHook = NativeMethods.SetWindowsHookEx(
                WM.WH_KEYBOARD_LL,
                keyboardHookProcedure,
                Marshal.GetHINSTANCE(
                Assembly.GetExecutingAssembly().GetModules()[0]),
                0);
            if (hKeyboardHook == 0)
            {
                le = Marshal.GetLastWin32Error();
                Logger.Log("Error installing keyboard hook: " + le.ToString(CultureInfo.CurrentCulture));
                er = true;
                Stop();
            }

            if (er)
            {
                if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                {
                    _ = MessageBox.Show(
                        Loc.T("安装键盘/鼠标钩子失败！", "Failed to install keyboard/mouse hook!"),
                        Loc.AppName,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
            else
            {
                Common.InitLastInputEventCount();
            }
        }

        internal void Stop()
        {
            if (hMouseHook != 0)
            {
                int retMouse = NativeMethods.UnhookWindowsHookEx(hMouseHook);
                hMouseHook = 0;
                if (retMouse == 0)
                {
                    int errorCode = Marshal.GetLastWin32Error();

                    // throw new Win32Exception(errorCode);
                    Logger.Log("Exception uninstalling Mouse hook, error code: " + errorCode.ToString(CultureInfo.CurrentCulture));
                }
            }

            if (hKeyboardHook != 0)
            {
                int retKeyboard = NativeMethods.UnhookWindowsHookEx(hKeyboardHook);
                hKeyboardHook = 0;
                if (retKeyboard == 0)
                {
                    int errorCode = Marshal.GetLastWin32Error();

                    // throw new Win32Exception(errorCode);
                    Logger.Log("Exception uninstalling keyboard hook, error code: " + errorCode.ToString(CultureInfo.CurrentCulture));
                }
            }
        }

        // Better performance, compared to Marshal.PtrToStructure.
        private static MouseLLHookStruct LParamToMouseLLHookStruct(IntPtr lParam)
        {
            unsafe
            {
                return *(MouseLLHookStruct*)lParam;
            }
        }

        private static KeyboardHookStruct LParamToKeyboardHookStruct(IntPtr lParam)
        {
            unsafe
            {
                return *(KeyboardHookStruct*)lParam;
            }
        }

        internal void SetRemoteLocation(MouseLocation location)
        {
            var point = location.ToPixels(MachineStuff.PrimaryScreenBounds);
            hookCallbackMouseData.X = point.X;
            hookCallbackMouseData.Y = point.Y;
        }

        private void DispatchRemoteMouseMove(int dx, int dy)
        {
            hookCallbackMouseData.X += dx;
            hookCallbackMouseData.Y += dy;

            if (hookCallbackMouseData.X < MachineStuff.PrimaryScreenBounds.Left)
            {
                hookCallbackMouseData.X = MachineStuff.PrimaryScreenBounds.Left - 1;
            }
            else if (hookCallbackMouseData.X > MachineStuff.PrimaryScreenBounds.Right)
            {
                hookCallbackMouseData.X = MachineStuff.PrimaryScreenBounds.Right + 1;
            }

            if (hookCallbackMouseData.Y < MachineStuff.PrimaryScreenBounds.Top)
            {
                hookCallbackMouseData.Y = MachineStuff.PrimaryScreenBounds.Top - 1;
            }
            else if (hookCallbackMouseData.Y > MachineStuff.PrimaryScreenBounds.Bottom)
            {
                hookCallbackMouseData.Y = MachineStuff.PrimaryScreenBounds.Bottom + 1;
            }

            hookCallbackMouseData.dwFlags = WM.WM_MOUSEMOVE;
            hookCallbackMouseData.WheelDelta = 0;

            MouseEvent?.Invoke(hookCallbackMouseData, dx, dy);
            DragDrop.DragDropStep01(WM.WM_MOUSEMOVE);
            DragDrop.DragDropStep09(WM.WM_MOUSEMOVE);
        }

        internal bool IsUsingHookDeltaFallback => usingHookDeltaFallback;

        internal void ProcessRawMouseMove(int dx, int dy)
        {
            pendingHookMoves = 0;
            usingHookDeltaFallback = false;

            if (MouseEvent == null || MachineStuff.NewDesMachineID == Common.MachineID || MachineStuff.NewDesMachineID == ID.ALL)
            {
                return;
            }

            bool trackPerf = PerformanceDiagnostics.Enabled;
            long perfStart = trackPerf ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            try
            {
                Event.InputEventCount++;
                Event.RealInputEventCount++;

                DispatchRemoteMouseMove(dx, dy);
            }
            finally
            {
                if (trackPerf)
                {
                    PerformanceDiagnostics.RecordRawCallback(System.Diagnostics.Stopwatch.GetTimestamp() - perfStart);
                }
            }
        }

        private int MouseHookProc(int nCode, int wParam, IntPtr lParam)
        {
            bool trackPerf = PerformanceDiagnostics.Enabled;
            long perfStart = trackPerf ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            int rv = 1, dx = 0, dy = 0;
            bool local = false;
            Event.InputEventCount++;

            try
            {
                if (nCode < 0)
                {
                    return NativeMethods.CallNextHookEx(hMouseHook, nCode, wParam, lParam);
                }

                var mouseHookStruct = LParamToMouseLLHookStruct(lParam);
                if (IsOwnMouseInput(mouseHookStruct, wParam))
                {
                    return NativeMethods.CallNextHookEx(hMouseHook, nCode, wParam, lParam);
                }

                if (wParam == WM.WM_MOUSEMOVE && !RawInputRegistered && PollingRateMonitor.IsMeasuring)
                {
                    PollingRateMonitor.RecordRawMove(System.Diagnostics.Stopwatch.GetTimestamp(), isPhysical: true);
                }

                Event.RealInputEventCount++;

                if (MachineStuff.NewDesMachineID == Common.MachineID || MachineStuff.NewDesMachineID == ID.ALL)
                {
                    local = true;
                    pendingHookMoves = 0;
                    usingHookDeltaFallback = false;
                    if (Common.MainFormVisible && !DragDrop.IsDropping)
                    {
                        Helper.MainFormDot();
                    }
                }

                if (MouseEvent != null)
                {
                    hookCallbackMouseData.dwFlags = wParam;

                    // Use WheelDelta to store XBUTTON1/XBUTTON2 data.
                    hookCallbackMouseData.WheelDelta = (short)((mouseHookStruct.MouseData >> 16) & 0xffff);

                    if (local)
                    {
                        hookCallbackMouseData.X = mouseHookStruct.Pt.x;
                        hookCallbackMouseData.Y = mouseHookStruct.Pt.y;

                        CustomCursor.ShowFakeMouseCursor(int.MinValue, int.MinValue);

                        MouseEvent(hookCallbackMouseData, dx, dy);
                        DragDrop.DragDropStep01(wParam);
                        DragDrop.DragDropStep09(wParam);
                    }
                    else if (wParam == WM.WM_MOUSEMOVE)
                    {
                        if (RawInputRegistered && !usingHookDeltaFallback)
                        {
                            pendingHookMoves++;
                            if (pendingHookMoves >= 5)
                            {
                                usingHookDeltaFallback = true;
                                Common.ParkMouseCursorForHookFallback();
                            }

                            DragDrop.DragDropStep01(wParam);
                            DragDrop.DragDropStep09(wParam);
                        }
                        else
                        {
                            if (!usingHookDeltaFallback)
                            {
                                usingHookDeltaFallback = true;
                                Common.ParkMouseCursorForHookFallback();
                                DragDrop.DragDropStep01(wParam);
                                DragDrop.DragDropStep09(wParam);
                            }
                            else
                            {
                                dx = mouseHookStruct.Pt.x - Common.LastPos.X;
                                dy = mouseHookStruct.Pt.y - Common.LastPos.Y;
                                DispatchRemoteMouseMove(dx, dy);
                            }
                        }
                    }
                    else
                    {
                        MouseEvent(hookCallbackMouseData, 0, 0);
                        DragDrop.DragDropStep01(wParam);
                        DragDrop.DragDropStep09(wParam);
                    }
                }

                if (local)
                {
                    rv = NativeMethods.CallNextHookEx(hMouseHook, nCode, wParam, lParam);
                }
            }
            catch (Exception e)
            {
                Logger.Log(e);
                rv = NativeMethods.CallNextHookEx(hMouseHook, nCode, wParam, lParam);
            }
            finally
            {
                if (trackPerf)
                {
                    PerformanceDiagnostics.RecordHookCallback(System.Diagnostics.Stopwatch.GetTimestamp() - perfStart);
                }
            }

            return rv;
        }

        private int KeyboardHookProc(int nCode, int wParam, IntPtr lParam)
        {
            Event.InputEventCount++;
            if (nCode < 0)
            {
                return NativeMethods.CallNextHookEx(hKeyboardHook, nCode, wParam, lParam);
            }

            var keyboardHookStruct = LParamToKeyboardHookStruct(lParam);
            if (IsOwnKeyInput(keyboardHookStruct))
            {
                return NativeMethods.CallNextHookEx(hKeyboardHook, nCode, wParam, lParam);
            }

            if ((keyboardHookStruct.Flags & (int)WM.LLKHF.UP) == 0 &&
                (VK)keyboardHookStruct.VkCode == VK.ESCAPE &&
                PollingRateMonitor.IsMeasuring)
            {
                PollingRateMonitor.Stop();
            }

            Event.RealInputEventCount++;
            hookCallbackKeybdData.dwFlags = keyboardHookStruct.Flags;
            hookCallbackKeybdData.wVk = (short)keyboardHookStruct.VkCode;

            if (KeyboardEvent != null)
            {
                if (!ProcessKeyEx(keyboardHookStruct.VkCode, keyboardHookStruct.Flags, hookCallbackKeybdData))
                {
                    return 1;
                }

                KeyboardEvent(hookCallbackKeybdData);
            }

            if (Common.DesMachineID == ID.NONE || Common.DesMachineID == ID.ALL || Common.DesMachineID == Common.MachineID)
            {
                return NativeMethods.CallNextHookEx(hKeyboardHook, nCode, wParam, lParam);
            }
            else
            {
                return 1;
            }
        }

        private bool ProcessKeyEx(int vkCode, int flags, KEYBDDATA hookCallbackKeybdData)
        {
            if ((flags & (int)WM.LLKHF.UP) == (int)WM.LLKHF.UP)
            {
                EasyMouseKeyDown = false;

                switch ((VK)vkCode)
                {
                    case VK.LWIN:
                    case VK.RWIN:
                        winDown = false;
                        break;

                    case VK.LCONTROL:
                    case VK.RCONTROL:
                        CtrlDown = false;
                        break;

                    case VK.LMENU:
                    case VK.RMENU:
                        altDown = false;
                        break;

                    case VK.LSHIFT:
                        shiftDown = false;
                        break;

                    default:
                        break;
                }
            }
            else
            {
                UpdateEasyMouseKeyDown((VK)vkCode);

                switch ((VK)vkCode)
                {
                    case VK.LWIN:
                    case VK.RWIN:
                        winDown = true;
                        break;

                    case VK.LCONTROL:
                    case VK.RCONTROL:
                        CtrlDown = true;
                        break;

                    case VK.LMENU:
                    case VK.RMENU:
                        altDown = true;
                        break;

                    case VK.LSHIFT:
                        shiftDown = true;
                        break;

                    case VK.DELETE:
                        if (CtrlDown && altDown)
                        {
                            CtrlDown = altDown = false;
                            KeyboardEvent(hookCallbackKeybdData);

                            if (Common.DesMachineID != ID.ALL)
                            {
                                MachineStuff.SwitchToMachine(Common.MachineName.Trim());
                            }

                            /*
#if CUSTOMIZE_LOGON_SCREEN
                           Common.DoSomethingInUIThread(delegate()
                           {
                               Common.MainForm.LoadNewLogonBackground();
                           });
#endif
* */
                        }

                        break;

                    case VK.ESCAPE:
                        if (Common.IsTopMostMessageNotNull())
                        {
                            Common.HideTopMostMessage();
                        }

                        break;

                    default:
                        Logger.LogDebug("X");
                        return ProcessHotKeys(vkCode, hookCallbackKeybdData);
                }
            }

            return true;
        }

        private void UpdateEasyMouseKeyDown(VK vkCode)
        {
            EasyMouseOption easyMouseOption = (EasyMouseOption)Setting.Values.EasyMouse;

            EasyMouseKeyDown = (easyMouseOption == EasyMouseOption.Ctrl && (vkCode == VK.LCONTROL || vkCode == VK.RCONTROL))
                || (easyMouseOption == EasyMouseOption.Shift && (vkCode == VK.LSHIFT || vkCode == VK.RSHIFT));
        }

        private static long lastHotKeyLockMachine;

        private static List<short> GetVkCodesList(InputShortcut hotkey)
        {
            var list = new List<short>();
            if (hotkey.Alt)
            {
                list.Add((short)VK.MENU);
            }

            if (hotkey.Shift)
            {
                list.Add((short)VK.SHIFT);
            }

            if (hotkey.Win)
            {
                list.Add((short)VK.LWIN);
            }

            if (hotkey.Ctrl)
            {
                list.Add((short)VK.CONTROL);
            }

            if (hotkey.Code != 0)
            {
                list.Add((short)hotkey.Code);
            }

            return list;
        }

        private bool ProcessHotKeys(int vkCode, KEYBDDATA hookCallbackKeybdData)
        {
            InputSettings input = Setting.Values.Input;
            if (input.HotKeySwitch2AllPC.Matches(vkCode, winDown, CtrlDown, altDown, shiftDown))
            {
                ResetLastSwitchKeys();
                MachineStuff.SwitchToMultipleMode(Common.DesMachineID != ID.ALL, true);
            }

            if (input.HotKeyToggleEasyMouse.Matches(vkCode, winDown, CtrlDown, altDown, shiftDown))
            {
                if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                {
                    EasyMouseOption easyMouseOption = (EasyMouseOption)Setting.Values.EasyMouse;

                    if (easyMouseOption is EasyMouseOption.Disable or EasyMouseOption.Enable)
                    {
                        Setting.Values.EasyMouse = (int)(easyMouseOption == EasyMouseOption.Disable ? EasyMouseOption.Enable : EasyMouseOption.Disable);

                        Common.ShowToolTip(
                            Loc.F(
                                "已通过快捷键将轻松鼠标切换为 [{0}]。可在设置窗口修改快捷键。",
                                "Easy Mouse toggled to [{0}] via hotkey. You can customize the hotkey in Settings.",
                                Loc.EasyMouseOptionName((EasyMouseOption)Setting.Values.EasyMouse)),
                            5000);
                        return false;
                    }
                }
            }
            else if (input.HotKeyLockMachine.Matches(vkCode, winDown, CtrlDown, altDown, shiftDown))
            {
                if (!Common.RunOnLogonDesktop
                    && !Common.RunOnScrSaverDesktop)
                {
                    if (Common.GetTick() - lastHotKeyLockMachine < 500)
                    {
                        MachineStuff.SwitchToMultipleMode(true, true);

                        var codes = GetVkCodesList(input.HotKeyLockMachine);

                        foreach (var code in codes)
                        {
                            hookCallbackKeybdData.wVk = code;
                            KeyboardEvent(hookCallbackKeybdData);
                        }

                        hookCallbackKeybdData.dwFlags |= (int)WM.LLKHF.UP;

                        foreach (var code in codes)
                        {
                            hookCallbackKeybdData.wVk = code;
                            KeyboardEvent(hookCallbackKeybdData);
                        }

                        MachineStuff.SwitchToMultipleMode(false, true);

                        // The target set was captured at enqueue time. Give the
                        // remote key-ups a bounded chance to leave before the
                        // desktop switch closes the sockets, off the hook.
                        var sent = Common.FlushMessageWritersAsync();
                        _ = System.Threading.Tasks.Task.Run(() =>
                        {
                            sent.Wait(250);
                            _ = NativeMethods.LockWorkStation();
                        });
                    }
                    else
                    {
                        KeyboardEvent(hookCallbackKeybdData);
                    }

                    lastHotKeyLockMachine = Common.GetTick();

                    return false;
                }
            }
            else if (input.HotKeyReconnect.Matches(vkCode, winDown, CtrlDown, altDown, shiftDown))
            {
                Common.ShowToolTip(Loc.T("正在重新连接...", "Reconnecting..."), 2000);
                Common.LastReconnectByHotKeyTime = Common.GetTick();
                InitAndCleanup.PleaseReopenSocket = InitAndCleanup.REOPEN_WHEN_HOTKEY;
                return false;
            }

            if (CtrlDown && altDown)
            {
                if (shiftDown && vkCode == Setting.Values.HotKeyExitMM &&
                    (Common.DesMachineID == Common.MachineID || Common.DesMachineID == ID.ALL))
                {
                    Common.DoSomethingInUIThread(() =>
                    {
                        Common.MainForm.NotifyIcon.Visible = false;

                        for (int i = 1; i < 10; i++)
                        {
                            Application.DoEvents();
                            Core.Thread.Sleep(20);
                        }

                        Common.MainForm.Quit(false, false);
                    });
                }
                else if (shiftDown || winDown)
                {
                    // The following else cases should work if control and alt modifiers are pressed. The hotkeys should still be captured.
                    // But if any of the other 2 modifiers (shift or win) are pressed, they hotkeys should not be activated.
                    // Issue #26597
                    return true;
                }
                else if (vkCode == input.HotKeySwitchMachine ||
                     vkCode == input.HotKeySwitchMachine + 1 ||
                     vkCode == input.HotKeySwitchMachine + 2 ||
                     vkCode == input.HotKeySwitchMachine + 3)
                {
                    if (Switch2(vkCode - input.HotKeySwitchMachine, input))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool Switch2(int index, InputSettings input)
        {
            if (index >= 0 && index < input.Matrix.Length)
            {
                string mcName = input.Matrix[index];
                if (!string.IsNullOrEmpty(mcName))
                {
                    InitAndCleanup.ReleaseAllKeys();
                    MachineStuff.SwitchToMachine(mcName);

                    if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                    {
                        Common.ShowToolTip(
                            Loc.F(
                                "已通过快捷键 Ctrl+Alt+{1}{2} 将控制权切换到 {0}",
                                "Switched control to {0} via Ctrl+Alt+{1}{2}",
                                mcName,
                                input.HotKeySwitchMachine == (int)VK.F1 ? "F" : string.Empty,
                                index + 1),
                            3000);
                    }

                    return true;
                }
            }

            return false;
        }

        internal void ResetLastSwitchKeys()
        {
            CtrlDown = winDown = altDown = false;
        }
    }
}
