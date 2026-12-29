// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// <summary>
//     Keyboard/Mouse hook callbacks are handled in the message loop of this form.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;

[module: SuppressMessage("Microsoft.Globalization", "CA1300:SpecifyMessageBoxOptions", Scope = "member", Target = "MouseWithoutBorders.frmInputCallback.#InstallKeyboardAndMouseHook()", Justification = "Dotnet port with style preservation")]

namespace MouseWithoutBorders
{
    internal partial class FrmInputCallback : System.Windows.Forms.Form
    {
        internal FrmInputCallback()
        {
            InitializeComponent();
        }

        private void FrmInputCallback_Load(object sender, EventArgs e)
        {
            InstallKeyboardAndMouseHook();
            Left = 0;
            Top = 0;
            Width = 0;
            Height = 0;
        }

        private void FrmInputCallback_Shown(object sender, EventArgs e)
        {
            Common.InputCallbackForm = this;
            Visible = false;
        }

        private void FrmInputCallback_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason != CloseReason.WindowsShutDown)
            {
                // e.Cancel = true;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RegisterRawMouseInput();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            UnregisterRawMouseInput();
            base.OnHandleDestroyed(e);
        }

        private void RegisterRawMouseInput()
        {
            NativeMethods.RAWINPUTDEVICE[] devices =
            {
                new NativeMethods.RAWINPUTDEVICE
                {
                    usUsagePage = 0x01,
                    usUsage = 0x02,
                    dwFlags = NativeMethods.RIDEV_INPUTSINK,
                    hwndTarget = Handle,
                },
            };

            bool registered = NativeMethods.RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<NativeMethods.RAWINPUTDEVICE>());
            InputHook.RawInputRegistered = registered;
            if (!registered)
            {
                Logger.Log($"RegisterRawInputDevices failed, error code: {Marshal.GetLastWin32Error()}");
            }
            else
            {
                Logger.LogDebug("RegisterRawInputDevices succeeded for mouse input sink.");
            }
        }

        private static void UnregisterRawMouseInput()
        {
            InputHook.RawInputRegistered = false;
            NativeMethods.RAWINPUTDEVICE[] devices =
            {
                new NativeMethods.RAWINPUTDEVICE
                {
                    usUsagePage = 0x01,
                    usUsage = 0x02,
                    dwFlags = NativeMethods.RIDEV_REMOVE,
                    hwndTarget = IntPtr.Zero,
                },
            };

            _ = NativeMethods.RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<NativeMethods.RAWINPUTDEVICE>());
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM.WM_INPUT)
            {
                ProcessRawInput(m.LParam);
            }

            base.WndProc(ref m);
        }

        private static unsafe void ProcessRawInput(IntPtr hRawInput)
        {
            uint headerSize = (uint)Marshal.SizeOf<NativeMethods.RAWINPUTHEADER>();
            uint minSize = (uint)Marshal.SizeOf<NativeMethods.RAWINPUT_MOUSE>();
            uint dwSize = 0;

            if (NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, IntPtr.Zero, ref dwSize, headerSize) == uint.MaxValue || dwSize < minSize)
            {
                return;
            }

            if (dwSize <= 128)
            {
                byte* stackBuffer = stackalloc byte[(int)dwSize];
                if (NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, (IntPtr)stackBuffer, ref dwSize, headerSize) != dwSize)
                {
                    return;
                }

                DispatchRawMouseBuffer(stackBuffer);
            }
            else
            {
                byte[] heapBuffer = new byte[dwSize];
                fixed (byte* ptr = heapBuffer)
                {
                    if (NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, (IntPtr)ptr, ref dwSize, headerSize) != dwSize)
                    {
                        return;
                    }

                    DispatchRawMouseBuffer(ptr);
                }
            }
        }

        private static unsafe void DispatchRawMouseBuffer(byte* buffer)
        {
            NativeMethods.RAWINPUT_MOUSE* raw = (NativeMethods.RAWINPUT_MOUSE*)buffer;
            if (raw->header.dwType != NativeMethods.RIM_TYPEMOUSE)
            {
                return;
            }

            int dx = raw->mouse.lLastX;
            int dy = raw->mouse.lLastY;
            bool isAbsolute = (raw->mouse.usFlags & NativeMethods.MOUSE_MOVE_ABSOLUTE) != 0;
            bool hasMove = (dx != 0 || dy != 0) && (!isAbsolute || raw->mouse.usButtonFlags == 0);
            if (hasMove && PollingRateMonitor.IsMeasuring)
            {
                bool isPhysical = raw->header.hDevice != IntPtr.Zero &&
                    raw->mouse.ulExtraInformation != InputSimulation.InjectionMarker;
                PollingRateMonitor.RecordRawMove(Stopwatch.GetTimestamp(), isPhysical);
            }

            if (isAbsolute ||
                raw->mouse.ulExtraInformation == InputSimulation.InjectionMarker)
            {
                return;
            }

            if (dx != 0 || dy != 0)
            {
                Common.Hook?.ProcessRawMouseMove(dx, dy);
            }
        }

        internal void InstallKeyboardAndMouseHook()
        {
            /*
             * Install hooks:
             * According to http://msdn.microsoft.com/en-us/library/ms644986(VS.85).aspx
             * we need to process the hook callback message fast enough so make the message loop thread a
             * high priority thread. (Mouse/Keyboard event is important)
             * */
            try
            {
                Common.Hook = new InputHook();
                Common.Hook.MouseEvent += new InputHook.MouseEvHandler(Event.MouseEvent);
                Common.Hook.KeyboardEvent += new InputHook.KeybdEvHandler(Event.KeybdEvent);

                Logger.Log("(((((Keyboard/Mouse hooks installed/reinstalled!)))))");
                /* The hook is called in the context of the thread that installed it.
                 * The call is made by sending a message to the thread that installed the hook.
                 * Therefore, the thread that installed the hook must have a message loop!!!
                 * */
            }
            catch (Win32Exception e)
            {
                _ = MessageBox.Show(
                    Loc.F("安装键鼠钩子失败，错误代码：{0}", "Error installing mouse/keyboard hook, error code: {0}", e.ErrorCode),
                    Loc.AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                Common.MainForm.Quit(false, false); // we are [STAThread] :)
            }

            // Thread.CurrentThread.Priority = ThreadPriority.Highest;
        }
    }
}
