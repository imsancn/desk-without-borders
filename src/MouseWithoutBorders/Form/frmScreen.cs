// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

using Microsoft.PowerToys.Telemetry;

// <summary>
//     Startup/main form + helper methods.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Properties;
using MouseWithoutBorders.Theme;

using Clipboard = MouseWithoutBorders.Core.Clipboard;
using Timer = System.Windows.Forms.Timer;

[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#ShowMouseWithoutBordersUiOnWinLogonDesktop(System.Boolean)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#ChangeIcon(System.Int32)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#UpdateMenu(MouseWithoutBorders.MachineInf[])", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#frmScreen_Load(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#MenuNewVersion(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#.ctor()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#helperTimer_Tick(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#LoadPlugins()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#menuPersonalizeLogonScrPluginClick(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Globalization", "CA1304:SpecifyCultureInfo", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#helperTimer_Tick(System.Object,System.EventArgs)", MessageId = "System.String.ToLower", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Maintainability", "CA1502:AvoidExcessiveComplexity", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#helperTimer_Tick(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Performance", "CA1814:PreferJaggedArraysOverMultidimensional", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#LogonLogo", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Performance", "CA1814:PreferJaggedArraysOverMultidimensional", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#frmScreen_Load(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Performance", "CA1800:DoNotCastUnnecessarily", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#LoadNewLogonBackground()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Performance", "CA1800:DoNotCastUnnecessarily", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#UncheckAllMenus()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#WndProc(System.Windows.Forms.Message&)", MessageId = "MouseWithoutBorders.NativeMethods.SendMessage(System.IntPtr,System.Int32,System.IntPtr,System.IntPtr)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#Destroy()", MessageId = "MouseWithoutBorders.NativeMethods.SendMessage(System.IntPtr,System.Int32,System.IntPtr,System.IntPtr)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA1806:DoNotIgnoreMethodResults", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#helperTimer_Tick(System.Object,System.EventArgs)", MessageId = "MouseWithoutBorders.NativeMethods.SendMessage(System.IntPtr,System.Int32,System.IntPtr,System.IntPtr)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Globalization", "CA1300:SpecifyMessageBoxOptions", Scope = "member", Target = "MouseWithoutBorders.frmScreen.#menuPersonalizeLogonScrPluginClick(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]

namespace MouseWithoutBorders
{
    internal partial class FrmScreen : System.Windows.Forms.Form
    {
#pragma warning disable CA2213 // Disposing is done by ComponentResourceManager
        private Cursor dotCur;
        private Cursor dropCur;
        private int[,] logonLogo;
        private Timer helperTimer;
#pragma warning restore CA2213

        private readonly FluentToolStripRenderer _menuRenderer = new FluentToolStripRenderer();
        private ToolStripMenuItem _menuLanguage;
        private ToolStripMenuItem _menuLangSystem;
        private ToolStripMenuItem _menuLangZh;
        private ToolStripMenuItem _menuLangEn;
        private FluentToast _trayToast;
        private Icon _ownedAppIcon;
        private bool _lastTrayConnectedState;
        private int _lastTrayIconCode = -1;
        private bool _lastTrayTaskbarDark;
        private string _lastTrayTooltipText;
        private int _trayWatchTicks;
        private bool _themeEventsHooked;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal int CurIcon { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal NotifyIcon NotifyIcon { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal System.Windows.Forms.ToolStripMenuItem MenuAllPC { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal System.Windows.Forms.ContextMenuStrip MainMenu { get; set; }

        internal FrmScreen()
        {
            InitializeComponent();
            InitializeFluentTheme();
            BuildLanguageMenu();
            ApplyLanguage();
            Text = Setting.Values.MyID;
            NotifyIcon.BalloonTipText = Loc.AppName;
            NotifyIcon.BalloonTipTitle = Loc.AppName;
            menuGenDumpFile.Visible = false;
            menuHelp.Visible = false;

            if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
            {
                FrmTransferProgress.BindToTracker();
            }

            Helper.WndProcCounter++;

            try
            {
                menuWindowsPhone.Visible = false; // No longer supported.
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        private void FrmScreen_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason != CloseReason.WindowsShutDown)
            {
                if (Tag == null)
                {
                    e.Cancel = true;
                }
            }
            else
            {
                Service.StartServiceAndSendLogoffSignal();
                Quit(true, true);
            }
        }

        internal void Destroy()
        {
            if (helperTimer != null)
            {
                helperTimer.Stop();
                helperTimer.Dispose();
                helperTimer = null;
            }

            UnhookThemeEvents();
            _trayToast?.Dispose();
            _trayToast = null;

            Icon trayIcon = NotifyIcon.Icon;
            FrmDebugOverlay.CloseOverlay();
            FrmTransferProgress.CloseOverlay();
            PerformanceDiagnostics.SetEnabled(false);
            NotifyIcon.Visible = false;
            NotifyIcon.Dispose();
            trayIcon?.Dispose();
            if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
            {
                Helper.RunDDHelper(true);
            }

            // Common.UnhookClipboard();
            Tag = "myself";
            Close();
        }

        internal void Quit(bool cleanup, bool isFormClosing)
        {
            Tag = "Quitting...";

            FrmDebugOverlay.CloseOverlay();
            FrmTransferProgress.CloseOverlay();
            PerformanceDiagnostics.SetEnabled(false);
            Setting.Values.SwitchCount += Common.SwitchCount;
            Process me = Process.GetCurrentProcess();
            Helper.WndProcCounter++;

            try
            {
                if (cleanup)
                {
                    InitAndCleanup.Cleanup();
                }

                Helper.WndProcCounter++;
                if (!Common.RunOnScrSaverDesktop)
                {
                    InitAndCleanup.ReleaseAllKeys();
                }

                Helper.RunDDHelper(true);

                if (Program.IsRunningAsSystem() && !Common.RunOnLogonDesktop)
                {
                    int myPid = me.Id;
                    int mySession = me.SessionId;
                    foreach (Process p in Process.GetProcessesByName(Common.BinaryName))
                    {
                        try
                        {
                            if (p.Id != myPid && p.SessionId == mySession)
                            {
                                p.KillProcess();
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Log($"Failed to terminate sibling DWB process: {ex.Message}");
                        }
                        finally
                        {
                            p.Dispose();
                        }
                    }
                }
            }
            catch (Exception e)
            {
                _ = MessageBox.Show(e.ToString());
            }

            Common.MMSleep(1);

            Application.Exit();
            me.KillProcess();
        }

        private void MenuExit_Click(object sender, EventArgs e)
        {
            PowerToysTelemetry.Log.WriteEvent(new MouseWithoutBorders.Telemetry.MouseWithoutBordersOldUIQuitEvent());

            Quit(true, false);
        }

        internal void MenuOnClick(object sender, EventArgs e)
        {
            string name = (sender as ToolStripMenuItem).Text;
            MachineStuff.SwitchToMachine(name);
        }

        internal void UpdateMenu()
        {
            try
            {
                ChangeIcon(-1);
                UpdateRestartAsAdminMenuItem();
                UpdateServiceModeMenuItem();
                while (MainMenu.Items[MainMenu.Items.Count - 1].Tag != null &&
                    ((string)MainMenu.Items[MainMenu.Items.Count - 1].Tag).StartsWith("MACHINE: ", StringComparison.CurrentCultureIgnoreCase))
                {
                    MainMenu.Items.Remove(MainMenu.Items[MainMenu.Items.Count - 1]);
                }

                while (menuSendScreenCapture.DropDown.Items[
                    menuSendScreenCapture.DropDown.Items.Count - 1] != menuSend2Myself)
                {
                    menuSendScreenCapture.DropDown.Items.Remove(menuSendScreenCapture.DropDown.Items[
                        menuSendScreenCapture.DropDown.Items.Count - 1]);
                }

                while (menuGetScreenCapture.DropDown.Items[
                    menuGetScreenCapture.DropDown.Items.Count - 1] != menuGetFromAll)
                {
                    menuGetScreenCapture.DropDown.Items.Remove(menuGetScreenCapture.DropDown.Items[
                        menuGetScreenCapture.DropDown.Items.Count - 1]);
                }

                for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
                {
                    string newMachine = MachineStuff.MachineMatrix[i].Trim();

                    if (MachineStuff.MachinePool.TryFindMachineByName(newMachine, out MachineInf inf) && MachinePool.IsAlive(inf))
                    {
                        ToolStripMenuItem newItem = new(
                            newMachine,
                            null,
                            new EventHandler(MenuOnClick));
                        newItem.Tag = "MACHINE: " + inf.Name;
                        newItem.ToolTipText = Loc.F("将键鼠控制切换到 {0}", "Switch control to {0}", newMachine);
                        newItem.Visible = true;
                        _ = MainMenu.Items.Add(newItem);

                        if (!newMachine.Equals(Common.MachineName.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            ToolStripMenuItem newItem2 = new(
                                inf.Name.Trim(),
                                null,
                                new EventHandler(MenuSendScreenCaptureClick));
                            newItem2.Visible = true;
                            _ = menuSendScreenCapture.DropDown.Items.Add(newItem2);

                            ToolStripMenuItem newItem3 = new(
                                inf.Name.Trim(),
                                null,
                                new EventHandler(MenuGetScreenCaptureClick));
                            newItem3.Visible = true;
                            _ = menuGetScreenCapture.DropDown.Items.Add(newItem3);
                        }
                    }
                }

                menuGetScreenCapture.DropDown.Items[0].Enabled = menuGetScreenCapture.DropDown.Items.Count > 1;
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        // We dont do something heavy in our timer
        private void FrmScreen_Load(object sender, EventArgs e)
        {
            try
            {
                // Common.UpdateMenu();
                // Common.HookClipboard();
                CurIcon = Common.ICON_ONE;
                ChangeIcon(-1);
                dotCur = CustomCursor.CreateDotCursor();
                Cursor = dotCur;
                using (Bitmap iconBitmap = Icon.ToBitmap())
                {
                    dropCur = CustomCursor.CreateCursor(iconBitmap, 0, 0);
                }

                BackColor = Color.White;
                Opacity = 0.15;
                _ = NativeMethods.ChangeWindowMessageFilterEx(Handle, (uint)NativeMethods.WM_SHOW_SETTINGS_FORM, 1, IntPtr.Zero);
                UpdateNotifyIcon();

                if (picLogonLogo.Image != null)
                {
                    Bitmap b = new(picLogonLogo.Image);
                    logonLogo = new int[b.Width, b.Height];

                    for (int i = 0; i < b.Width; i++)
                    {
                        for (int j = 0; j < b.Height; j++)
                        {
                            Color c = b.GetPixel(i, j);
                            logonLogo[i, j] = !(c.G == 255 && c.R == 0 && c.B == 0) ? (c.B << 16) | (c.G << 8) | c.R : -1;
                        }
                    }

                    b.Dispose();
                }
            }
            catch (Exception ex)
            {
                BackColor = Color.White;
                Opacity = 0.15;
                Logger.Log(ex);
            }

            helperTimer = new System.Windows.Forms.Timer();
            helperTimer.Interval = 100;
            helperTimer.Tick += new EventHandler(HelperTimer_Tick);
            helperTimer.Start();
            Helper.WndProcCounter++;

            if (Environment.OSVersion.Version.Major > 6 ||
                   (Environment.OSVersion.Version.Major == 6 && Environment.OSVersion.Version.Minor >= 1))
            {
                // Win7 up
                _ = NativeMethods.ChangeWindowMessageFilterEx(Handle, NativeMethods.WM_SHOW_SETTINGS_FORM, 1, IntPtr.Zero);
            }
        }

        private long count = 21;

        // private bool checkForNewVersion;
#if USING_FORM
        private static frmLogon fLogon = null;
#endif
        private bool busy;
        private bool shownSetupFormOneTime;
        private bool myDesktopNotActive;

        private void HelperTimer_Tick(object sender, EventArgs e)
        {
            Helper.WndProcCounter++;

            WatchTrayIconState();

            if (busy)
            {
                return;
            }

            busy = true;

            try
            {
                if (!WinAPI.IsMyDesktopActive() || !WinAPI.IsCurrentSessionAllowed())
                {
                    myDesktopNotActive = true;

                    SocketStuff sk = Common.Sk;

                    // We are not on application desktop
                    if (sk != null)
                    {
                        turnedOff = true;
                        Common.SecondOpenSocketTry = false;
                        sk.Close(false);
                        Common.Sk = null;
                        count = 21;
#if USING_FORM
                        if (fLogon != null) fLogon.Hide();
#endif

                        if (Common.MainFormVisible)
                        {
                            Helper.MainFormDot();
                        }

                        InputSimulation.ResetSystemKeyFlags();

                        Common.DoSomethingInTheInputCallbackThread(() =>
                        {
                            Common.Hook?.ResetLastSwitchKeys();
                        });

                        WinAPI.CheckForDesktopSwitchEvent(true);
                    }
                }
                else
                {
                    if (Common.Sk == null)
                    {
                        if (!Common.SecondOpenSocketTry)
                        {
                            if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop && !Helper.GetUserName())
                            {
                                // While Windows 8 is hybrid-shutting down, user name would be empty (as returned from the .Net API), we should not do anything in this case.
                                Logger.LogDebug("No active user.");
                                Thread.Sleep(1000);
                                busy = false;
                                return;
                            }

                            if (myDesktopNotActive)
                            {
                                myDesktopNotActive = false;
                                Setting.Values.UpdateRuntimeKey();
                            }

                            MachineStuff.UpdateMachinePoolStringSetting();

                            if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop && (Setting.Values.FirstRun || Encryption.KeyCorrupted))
                            {
                                if (!shownSetupFormOneTime)
                                {
                                    shownSetupFormOneTime = true;
                                    MachineStuff.ShowMachineMatrix();

                                    if (Encryption.KeyCorrupted && !Setting.Values.FirstRun)
                                    {
                                        Encryption.KeyCorrupted = false;
                                        string msg = Loc.T("安全密钥已损坏，请重新设置。", "Security key is corrupted. Please set a new key.");
                                        MessageBox.Show(msg, Loc.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                    }
                                }
                            }
                        }

                        Common.ReopenSockets(false);
                        Common.SecondOpenSocketTry = true;

                        if (Common.Sk != null)
                        {
                            Common.SendHello();
                            Common.SendHeartBeat();

                            if (!Common.RunOnScrSaverDesktop && !Common.RunOnLogonDesktop)
                            {
                                NotifyIcon.Visible = false;
                                NotifyIcon.Visible = Setting.Values.ShowOriginalUI;

                                // Common.ReHookClipboard();
                            }

                            Helper.RunDDHelper();
                        }

                        count = 0;

                        InitAndCleanup.InitDone = true;
#if SHOW_ON_WINLOGON
                        if (Common.RunOnLogonDesktop)
                        {
                            ShowMouseWithoutBordersUiOnWinLogonDesktop(true);
                        }
#endif
                    }

                    if ((count % 2) == 0)
                    {
                        if (InitAndCleanup.PleaseReopenSocket == 10)
                        {
                            InitAndCleanup.PleaseReopenSocket = 0;
                            Thread.Sleep(1000);
                            Common.GetMachineName();
                            Logger.LogDebug("Network change triggered socket reopen.");
                            Common.ReopenSockets(false);
                        }
                        else if (Common.Sk != null && !Setting.Values.FirstRun && !SocketStuff.InvalidKeyFound && count > 0 && count % 150 == 0 && Common.HasDisconnectedConfiguredPeers())
                        {
                            MachineStuff.UpdateClientSockets("periodic_reconnect");
                        }

                        if (InitAndCleanup.PleaseReopenSocket == InitAndCleanup.REOPEN_WHEN_HOTKEY)
                        {
                            InitAndCleanup.PleaseReopenSocket = 0;
                            Common.ReopenSockets(true);
                        }
                        else if (InitAndCleanup.PleaseReopenSocket == InitAndCleanup.REOPEN_WHEN_WSAECONNRESET)
                        {
                            InitAndCleanup.PleaseReopenSocket = 0;
                            Thread.Sleep(1000);
                            MachineStuff.UpdateClientSockets("REOPEN_WHEN_WSAECONNRESET");
                        }

                        if (Common.RunOnLogonDesktop)
                        {
                            PaintMyNameOnDesktop();
                        }

                        /*
                        if (checkClipboard)
                        {
                            Common.CtrlC = -1;
                            checkClipboard = false;
                            Common.CheckClipboard();
                        }
                        else if (--Common.CtrlC == 0)//Giving some timeout from the time Ctrl+C
                        {
                            if ((Common.GetTick() - Common.LastClipboardEventTime > 5000) && Common.CheckClipboard())
                            {
                                Common.ReHookClipboard();
                            }
                        }
                         * */
                    }

                    // One more time after 1/3 minutes (Sometimes XP has explorer started late)
                    if (count == 600 || count == 1800)
                    {
                        Helper.RunDDHelper();
                    }

                    if (count == 600)
                    {
                        if (!Encryption.GeneratedKey)
                        {
                            Setting.Values.UpdateRuntimeKey();

                            if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                            {
                                MachineStuff.ShowMachineMatrix();

                                Common.MatrixForm?.UpdateKeyTextBox();

                                Common.Sk?.Close(false);

                                Common.ShowToolTip(Loc.T("请先在其中一台电脑上生成安全密钥。", "Please generate a security key on one of the computers first."), 10000);
                            }
                        }
                        else if (!Encryption.KeyCorrupted && !Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop && !Setting.Values.FirstRun && Common.AtLeastOneSocketConnected())
                        {
                            int myKeyDaysToExpire = Setting.Values.MyKeyDaysToExpire;

                            if (myKeyDaysToExpire <= 0)
                            {
                                MachineStuff.ShowMachineMatrix();

                                Common.Sk?.Close(false);

                                string msg = Loc.T("安全密钥已过期，请生成新的密钥。", "Security key has expired. Please generate a new key.");
                                Common.ShowToolTip(msg, 10000);
                            }
                            else if (myKeyDaysToExpire <= 15)
                            {
                                Common.ShowToolTip(Loc.F("安全密钥将在 {0} 天后过期，请重新生成。", "Security key will expire in {0} days. Please regenerate it.", myKeyDaysToExpire), 10000);
                            }
                        }
                    }
                }

                if (count == 20)
                {
#if SHOW_ON_WINLOGON
                    // if (Common.RunOnLogonDesktop) ShowMouseWithoutBordersUiOnWinLogonDesktop(false);
#endif
                    WinAPI.CheckForDesktopSwitchEvent(true);
                    MachineStuff.UpdateClientSockets("helperTimer_Tick"); // Sockets may be closed by the remote host when both machines switch desktop at the same time.
                }

                count++;
                if (count % 5 == 0)
                {
                    if (Common.RunOnLogonDesktop)
                    {
                        ShowMessageOnLogonDesktop(Common.DesMachineID != ID.ALL);
                    }

                    if (Common.ToggleIcons != null)
                    {
                        Helper.ToggleIcon();
                    }

                    if (count % 20 == 0)
                    {
                        Logger.LogStatistics();

                        // Publish the repaired layout through the same snapshot as a UI edit.
                        string[] matrix = MachineStuff.MachineMatrix;
                        int empty = Array.FindIndex(matrix, string.IsNullOrEmpty);
                        if (empty >= 0 && !MachineStuff.InMachineMatrix(Common.MachineName))
                        {
                            var updated = (string[])matrix.Clone();
                            updated[empty] = Common.MachineName;
                            MachineStuff.MachineMatrix = updated;
                        }

                        if (count % 600 == 0 && Common.Sk != null)
                        {
                            // Send out Heartbeat every 1 or 5 mins
                            if (Setting.Values.BlockScreenSaver || count % 3000 == 0)
                            {
                                Common.SendAwakeBeat();
                                MachineStuff.RemoveDeadMachines();

                                // GC.Collect();
                                // GC.WaitForPendingFinalizers();
                            }

                            Common.CloseAnUnusedSocket();
                        }
                    }
                    else if ((count % 36005) == 0)
                    {// One hour
                        Event.SaveSwitchCount();

                        int rv = 0;

                        if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop && WinAPI.IsMyDesktopActive() && (rv = Helper.SendMessageToHelper(0x400, IntPtr.Zero, IntPtr.Zero)) <= 0)
                        {
                            Logger.TelemetryLogTrace($"{Helper.HELPER_FORM_TEXT} not found: {rv}", SeverityLevel.Warning);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
            finally
            {
                busy = false;
            }
        }

        private void MenuDebugOverlay_Click(object sender, EventArgs e)
        {
            if (FrmDebugOverlay.IsOverlayVisible)
            {
                FrmDebugOverlay.CloseOverlay();
            }
            else
            {
                PerformanceDiagnostics.SetEnabled(true);
                FrmDebugOverlay.ShowOverlay();
            }
        }

        private void MenuPairByIp_Click(object sender, EventArgs e)
        {
            PairingManager.ShowIpPairingDialog();
        }

        private void MenuMachineMatrix_Click(object sender, EventArgs e)
        {
            MachineStuff.ShowMachineMatrix();
        }

        private void FrmScreen_MouseMove(object sender, MouseEventArgs e)
        {
            if (!Core.DragDrop.IsDropping)
            {
                if (Cursor != dotCur)
                {
                    Cursor = dotCur;
                    Refresh();

                    // Application.DoEvents();
                }
            }
        }

        private static bool GetTaskbarDarkTheme()
        {
            string userSid = null;
            if (Program.IsRunningAsSystem())
            {
                try
                {
                    userSid = Program.GetInteractiveSessionUserSid(Process.GetCurrentProcess().SessionId).Value;
                }
                catch
                {
                    userSid = null;
                }
            }

            return DwbIconFactory.IsTaskbarDarkTheme(userSid);
        }

        internal void ChangeIcon(int iconCode)
        {
            try
            {
                bool isConnected = Common.AtLeastOneSocketConnected();
                bool isTaskbarDark = GetTaskbarDarkTheme();

                Logger.LogDebug($"Changing icon to {iconCode}.");

                // CreateTrayIcon returns a managed clone that owns no raw HICON, so plain Dispose is correct (never DestroyIcon).
                Icon newIcon = DwbIconFactory.CreateTrayIcon(CurIcon, iconCode, isConnected, isTaskbarDark);
                Icon oldIcon = NotifyIcon.Icon;
                NotifyIcon.Icon = newIcon;
                if (oldIcon != null && !ReferenceEquals(oldIcon, newIcon))
                {
                    oldIcon.Dispose();
                }

                _lastTrayConnectedState = isConnected;
                _lastTrayIconCode = iconCode;
                _lastTrayTaskbarDark = isTaskbarDark;
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        private void InitializeFluentTheme()
        {
            try
            {
                _ownedAppIcon = DwbIconFactory.CreateAppIcon();
                Icon = _ownedAppIcon;
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }

            MainMenu.Renderer = _menuRenderer;
            MainMenu.ShowImageMargin = true;
            MainMenu.Font = ThemePalette.CreateUiFont(9.5f);
            MainMenu.Padding = new Padding(4);
            ApplyMenuTheme(ThemeManager.Current);

            ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
            LanguageManager.LanguageChanged += LanguageManager_LanguageChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
            _themeEventsHooked = true;
        }

        private void BuildLanguageMenu()
        {
            _menuLanguage = new ToolStripMenuItem();
            _menuLangSystem = new ToolStripMenuItem { CheckOnClick = false };
            _menuLangZh = new ToolStripMenuItem("简体中文") { CheckOnClick = false };
            _menuLangEn = new ToolStripMenuItem("English") { CheckOnClick = false };

            _menuLangSystem.Click += (_, _) => LanguageManager.SetLanguage(AppLanguage.System, persist: true);
            _menuLangZh.Click += (_, _) => LanguageManager.SetLanguage(AppLanguage.ZhCn, persist: true);
            _menuLangEn.Click += (_, _) => LanguageManager.SetLanguage(AppLanguage.EnUs, persist: true);

            _menuLanguage.DropDownItems.Add(_menuLangSystem);
            _menuLanguage.DropDownItems.Add(_menuLangZh);
            _menuLanguage.DropDownItems.Add(_menuLangEn);

            int insertIdx = MainMenu.Items.IndexOf(menuMachineMatrix);
            if (insertIdx >= 0)
            {
                MainMenu.Items.Insert(insertIdx, _menuLanguage);
            }
            else
            {
                MainMenu.Items.Add(_menuLanguage);
            }

            SyncLanguageMenuChecks();
        }

        private void SyncLanguageMenuChecks()
        {
            if (_menuLangSystem == null)
            {
                return;
            }

            AppLanguage mode = LanguageManager.CurrentMode;
            _menuLangSystem.Checked = mode == AppLanguage.System;
            _menuLangZh.Checked = mode == AppLanguage.ZhCn;
            _menuLangEn.Checked = mode == AppLanguage.EnUs;
        }

        private void LanguageManager_LanguageChanged(object sender, EventArgs e)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated)
                {
                    return;
                }

                BeginInvoke(new MethodInvoker(() =>
                {
                    if (!IsDisposed)
                    {
                        ApplyLanguage();
                    }
                }));
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        private void ApplyLanguage()
        {
            menuExit.Text = Loc.T("退出(&X)", "Exit (&X)");
            menuViewLogs.Text = Loc.T("查看运行日志(&L)", "View Logs (&L)");
            menuViewLogs.ToolTipText = Loc.T("打开运行日志查看器，查看连接记录与异常堆栈。", "Open the log viewer to inspect connections and errors.");
            menuAbout.Text = Loc.T("关于(&B)", "About (&B)");
            menuHelp.Text = Loc.T("帮助与常见问题(&H)", "Help & FAQ (&H)");
            menuGenDumpFile.Text = Loc.T("生成诊断日志(&G)", "Generate Diagnostic Log (&G)");
            menuGenDumpFile.ToolTipText = Loc.T("创建用于排查问题的日志文件，保存在程序目录或临时目录中。", "Create a diagnostic log file in the app or temp folder.");
            menuGetScreenCapture.Text = Loc.T("从以下电脑获取截图(&G)", "Capture Screen From (&G)");
            menuGetFromAll.Text = Loc.T("全部", "All");
            menuSendScreenCapture.Text = Loc.T("发送截图到(&C)", "Send Screenshot To (&C)");
            allToolStripMenuItem.Text = Loc.T("全部", "All");
            menuSend2Myself.Text = Loc.T("本机", "This PC");
            menuReinstallKeyboardAndMouseHook.Text = Loc.T("重新安装输入钩子(&R)", "Reinstall Input Hook (&R)");
            menuReinstallKeyboardAndMouseHook.ToolTipText = Loc.T("当键鼠跨屏控制失效时可尝试重新安装输入钩子。", "Try reinstalling the input hook if cross-screen control stops working.");
            menuDebugOverlay.Text = Loc.T("性能监控浮窗(&D)", "Performance Overlay (&D)");
            menuDebugOverlay.ToolTipText = Loc.T("显示或隐藏置顶性能监控浮窗（延迟、接收堆积、速率）。", "Show or hide the always-on-top performance overlay.");
            menuPairByIp.Text = Loc.T("通过 IP 配对电脑(&P)...", "Pair PC by IP (&P)...");
            menuPairByIp.ToolTipText = Loc.T("输入另一台电脑的局域网 IP 地址主动发起配对，双方核对验证码确认。", "Enter another PC's LAN IP to start pairing with code verification.");
            menuMachineMatrix.Text = Loc.T("设置(&S)", "Settings (&S)");
            MenuAllPC.Text = Loc.T("控制所有电脑（多播模式）(&A)", "Control All PCs (Broadcast) (&A)");
            MenuAllPC.ToolTipText = Loc.T("将键鼠操作同步发送到所有已连接的电脑。", "Send keyboard and mouse input to all connected PCs simultaneously.");

            if (_menuLanguage != null)
            {
                _menuLanguage.Text = Loc.T("语言 (Language)", "Language (语言)");
                _menuLangSystem.Text = Loc.T("跟随系统", "System");
                SyncLanguageMenuChecks();
            }

            UpdateRestartAsAdminMenuItem();
            UpdateServiceModeMenuItem();

            NotifyIcon.BalloonTipTitle = Loc.AppName;
            NotifyIcon.BalloonTipText = Loc.AppName;
            _lastTrayTooltipText = null;
            UpdateNotifyIcon();
        }

        private void UnhookThemeEvents()
        {
            if (!_themeEventsHooked)
            {
                return;
            }

            _themeEventsHooked = false;
            ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
            LanguageManager.LanguageChanged -= LanguageManager_LanguageChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
        }

        private void DisposeThemeResources()
        {
            UnhookThemeEvents();
            _trayToast?.Dispose();
            _trayToast = null;

            Icon appIcon = _ownedAppIcon;
            _ownedAppIcon = null;
            appIcon?.Dispose();
        }

        private void ThemeManager_ThemeChanged(object sender, EventArgs e)
        {
            RequestTrayRefresh(true);
        }

        private void SystemEvents_UserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            if (e.Category == Microsoft.Win32.UserPreferenceCategory.General ||
                e.Category == Microsoft.Win32.UserPreferenceCategory.Color ||
                e.Category == Microsoft.Win32.UserPreferenceCategory.VisualStyle)
            {
                RequestTrayRefresh(false);
            }
        }

        private void RequestTrayRefresh(bool themeChanged)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated)
                {
                    return;
                }

                BeginInvoke(new MethodInvoker(() =>
                {
                    if (IsDisposed)
                    {
                        return;
                    }

                    if (themeChanged)
                    {
                        ApplyMenuTheme(ThemeManager.Current);
                    }

                    ChangeIcon(_lastTrayIconCode);
                }));
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        // Lightweight: only re-render the tray icon when connection state or taskbar theme really flips.
        private void WatchTrayIconState()
        {
            if (++_trayWatchTicks < 5)
            {
                return;
            }

            _trayWatchTicks = 0;

            try
            {
                bool isConnected = Common.AtLeastOneSocketConnected();
                bool isTaskbarDark = GetTaskbarDarkTheme();
                if (isConnected != _lastTrayConnectedState || isTaskbarDark != _lastTrayTaskbarDark)
                {
                    ChangeIcon(_lastTrayIconCode);
                }

                string tooltipText = BuildTrayTooltipText();
                if (!string.Equals(tooltipText, _lastTrayTooltipText, StringComparison.Ordinal))
                {
                    _lastTrayTooltipText = tooltipText;
                    SetTrayIconText(tooltipText);
                }
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        private void ApplyMenuTheme(ThemePalette palette)
        {
            try
            {
                _menuRenderer.ApplyTheme(palette);
                _trayToast?.ApplyTheme(palette);
                MainMenu.BackColor = palette.CardBg;
                MainMenu.ForeColor = palette.Text;
                ApplyMenuItemColors(MainMenu.Items, palette);

                if (menuPairByIp != null)
                {
                    menuPairByIp.ForeColor = palette.Accent;
                }

                if (menuRestartAsAdmin != null && Program.HasElevatedInputPrivilege())
                {
                    menuRestartAsAdmin.ForeColor = palette.Success;
                }

                MainMenu.Invalidate();
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        private void ApplyMenuItemColors(ToolStripItemCollection items, ThemePalette palette)
        {
            foreach (ToolStripItem item in items)
            {
                if (item is ToolStripSeparator)
                {
                    continue;
                }

                item.ForeColor = palette.Text;

                if (item is ToolStripDropDownItem dropDownItem && dropDownItem.HasDropDownItems)
                {
                    dropDownItem.DropDown.Renderer = _menuRenderer;
                    dropDownItem.DropDown.BackColor = palette.CardBg;
                    dropDownItem.DropDown.ForeColor = palette.Text;
                    dropDownItem.DropDown.Font = MainMenu.Font;
                    ApplyMenuItemColors(dropDownItem.DropDownItems, palette);
                }
            }
        }

        internal void MenuAllPC_Click(object sender, EventArgs e)
        {
            Logger.LogDebug("menuAllPC_Click");
            MachineStuff.SwitchToMultipleMode(MenuAllPC.Checked, true);
            CurIcon = MenuAllPC.Checked ? Common.ICON_ALL : Common.ICON_ONE;
            ChangeIcon(CurIcon);
        }

        internal void UpdateMultipleModeIconAndMenu()
        {
            Common.DoSomethingInUIThread(() =>
            {
                MenuAllPC.Checked = MachineStuff.NewDesMachineID == ID.ALL;
                CurIcon = MenuAllPC.Checked ? Common.ICON_ALL : Common.ICON_ONE;
                ChangeIcon(CurIcon);
            });
        }

        internal void UpdateDropOverlay(bool visible)
        {
            if (!visible)
            {
                Helper.MainFormDot();
                if (Cursor != dotCur)
                {
                    Cursor = dotCur;
                }

                return;
            }

            Point p = default;
            _ = NativeMethods.GetCursorPos(ref p);
            const int size = 70;
            SetBounds(p.X - (size / 3), p.Y - (size / 3), size, size);
            if (Cursor != dropCur)
            {
                Cursor = dropCur;
            }

            if (!Visible || BackColor != Color.White || Opacity != 0.15)
            {
                BackColor = Color.White;
                Opacity = 0.15;
                Show();
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_ENDSESSION = 0x0016;
            const int WM_QUERYENDSESSION = 0x0011;

            // const int WM_DRAWCLIPBOARD = 0x0308;
            // const int WM_CHANGECBCHAIN = 0x030D;
            switch (m.Msg)
            {
                /*
                case WM_DRAWCLIPBOARD:
                    if (Common.NextClipboardViewer != IntPtr.Zero && Common.NextClipboardViewer != this.Handle)
                    {
                        int rv = NativeMethods.SendMessage(Common.NextClipboardViewer, m.Msg, m.WParam, m.LParam);
                        Common.Log("SendMessage returned " + rv.ToString(CultureInfo.CurrentCulture));
                    }

                    if (Common.GetTick() - Common.LastClipboardEventTime < 1000)
                    {
                        Common.Log("GetTick() - lastClipboardEventTime < 1000");
                        Common.LastClipboardEventTime = Common.GetTick();
                        return;
                    }
                    Common.LastClipboardEventTime = Common.GetTick();

                    checkClipboard = true;//Do the task in a next message loop.
                    break;

                case WM_CHANGECBCHAIN:
                    if (m.WParam == Common.NextClipboardViewer)
                        Common.NextClipboardViewer = m.LParam;
                    else
                        if (Common.NextClipboardViewer != IntPtr.Zero && Common.NextClipboardViewer != this.Handle)
                        {
                            int rv = NativeMethods.SendMessage(Common.NextClipboardViewer, m.Msg, m.WParam, m.LParam);
                            Common.Log("SendMessage returned " + rv.ToString(CultureInfo.CurrentCulture));
                        }
                    break;
                */

                case NativeMethods.WM_SHOW_DRAG_DROP:
                    UpdateDropOverlay(true);
                    break;

                case NativeMethods.WM_HIDE_DRAG_DROP:
                    UpdateDropOverlay(false);
                    break;

                case NativeMethods.WM_HIDE_DD_HELPER:
                    _ = Core.DragDrop.HideHelperAsync(m.LParam.ToInt64(), m.WParam.ToInt32() == 1);
                    break;

                case NativeMethods.WM_CHECK_EXPLORER_DRAG_DROP:
                    Logger.LogDebug("Got WM_CHECK_EXPLORER_DRAG_DROP!");
                    Core.DragDrop.DragDropStep04();
                    break;

                case NativeMethods.WM_QUIT:
                    // Quit(true);
                    break;

                case NativeMethods.WM_SWITCH:
                    break;

                case WM_QUERYENDSESSION:
                    Logger.LogDebug("WM_QUERYENDSESSION...");
                    Service.StartServiceAndSendLogoffSignal();
                    break;

                case WM_ENDSESSION:
                    Quit(true, true);
                    break;

                case NativeMethods.WM_SHOW_SETTINGS_FORM:
                    if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
                    {
                        MachineStuff.ShowMachineMatrix();
                    }

                    break;

                default:
                    base.WndProc(ref m);
                    break;
            }
        }

        private void NotifyIcon_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                MachineStuff.ShowMachineMatrix();
            }
        }

        internal void SetTrayIconText(string value)
        {
            value ??= string.Empty;
            if (value.Length > 63)
            {
                int len = 63;
                if (char.IsHighSurrogate(value[len - 1]))
                {
                    len--;
                }

                value = value[..len];
            }

            if (!string.Equals(NotifyIcon.Text, value, StringComparison.Ordinal))
            {
                NotifyIcon.Text = value;
            }
        }

        private static string GetMachineStatusDot(string machineName)
        {
            if (machineName.Equals(Common.MachineName, StringComparison.OrdinalIgnoreCase))
            {
                return "\U0001F535";
            }

            SocketStatus dominant = SocketStatus.NA;
            SocketStuff sk = Common.Sk;
            if (sk != null)
            {
                lock (sk.TcpSocketsLock)
                {
                    if (sk.TcpSockets != null)
                    {
                        foreach (TcpSk t in sk.TcpSockets)
                        {
                            if (t != null && !string.IsNullOrEmpty(t.MachineName) && machineName.Equals(t.MachineName, StringComparison.OrdinalIgnoreCase) && t.Status > dominant)
                            {
                                dominant = t.Status;
                            }
                        }
                    }
                }
            }

            return dominant switch
            {
                SocketStatus.Connected => "\U0001F7E2",
                SocketStatus.Connecting or SocketStatus.Handshaking or SocketStatus.Resolving => "\U0001F7E1",
                SocketStatus.InvalidKey or SocketStatus.Timeout or SocketStatus.Error or SocketStatus.SendError => "\U0001F534",
                _ => "\u26AA",
            };
        }

        private static string BuildTrayTooltipText()
        {
            string[] x = MachineStuff.MachineMatrix;
            var entries = new List<(string Dot, string Name)>();
            if (x != null)
            {
                foreach (string raw in x)
                {
                    string name = raw?.Trim();
                    if (!string.IsNullOrEmpty(name))
                    {
                        entries.Add((GetMachineStatusDot(name), name));
                    }
                }
            }

            if (entries.Count == 0)
            {
                return Loc.AppName;
            }

            int fixedOverhead = entries.Count - 1;
            int totalLength = fixedOverhead;
            foreach ((string dot, string name) in entries)
            {
                int entryOverhead = dot.Length + 1;
                fixedOverhead += entryOverhead;
                totalLength += entryOverhead + name.Length;
            }

            int maxNameLen = int.MaxValue;
            if (totalLength > 63)
            {
                int remaining = Math.Max(0, 63 - fixedOverhead);
                maxNameLen = Math.Max(1, remaining / entries.Count);
            }

            var lines = new string[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                (string dot, string name) = entries[i];
                if (name.Length > maxNameLen)
                {
                    if (maxNameLen > 1)
                    {
                        int cut = maxNameLen - 1;
                        if (char.IsHighSurrogate(name[cut - 1]))
                        {
                            cut--;
                        }

                        name = cut > 0 ? string.Concat(name.AsSpan(0, cut), "…") : "…";
                    }
                    else
                    {
                        name = char.IsHighSurrogate(name[0]) ? "…" : name[..1];
                    }
                }

                lines[i] = $"{dot} {name}";
            }

            return string.Join("\n", lines);
        }

        internal void UpdateNotifyIcon()
        {
            string iconText = BuildTrayTooltipText();
            _lastTrayTooltipText = iconText;
            SetTrayIconText(iconText);
        }

        internal void ShowToolTip(string txt, int timeOutInMilliseconds, ToolTipIcon icon = ToolTipIcon.Info, bool forceEvenIfHidingOldUI = false)
        {
            if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
            {
                return;
            }

            if (!forceEvenIfHidingOldUI && !Setting.Values.ShowOriginalUI)
            {
                return;
            }

            if (IsDisposed || string.IsNullOrWhiteSpace(txt))
            {
                return;
            }

            _trayToast ??= new FluentToast();
            _trayToast.ShowMessage(icon, txt.Trim(), timeOutInMilliseconds, title: Loc.AppName);
        }

        private void MenuSendScreenCaptureClick(object sender, EventArgs e)
        {
            var clickedItem = sender as ToolStripMenuItem;
            string menuCaption = clickedItem.Text;
            string captureFile = Common.CaptureScreen();

            if (captureFile != null && File.Exists(captureFile))
            {
                if (clickedItem == menuSend2Myself)
                {
                    Common.OpenImage(captureFile);
                }
                else
                {
                    Common.SendImage(clickedItem == allToolStripMenuItem ? "All" : menuCaption, captureFile);
                }
            }
        }

        private void MenuGetScreenCaptureClick(object sender, EventArgs e)
        {
            var clickedItem = sender as ToolStripMenuItem;
            string menuCaption = clickedItem.Text;

            // Send CaptureScreenCommand
            ID des = clickedItem == menuGetFromAll ? ID.ALL : MachineStuff.IdFromName(menuCaption);
            Common.SendPackage(des, PackageType.CaptureScreenCommand);
        }

        private void FrmScreen_Shown(object sender, EventArgs e)
        {
            MachineStuff.AssertOneInstancePerDesktopSession();

            Common.MainForm = this;
            Hide();
            if (!Common.RunOnLogonDesktop && !Common.RunOnScrSaverDesktop)
            {
                NotifyIcon.Visible = false;
                NotifyIcon.Visible = Setting.Values.ShowOriginalUI;
            }

            if (Program.ShowServiceModeErrorTooltip)
            {
                Common.ShowToolTip(
                    Loc.T(
                        "无法启动系统服务，将以非服务模式继续运行。如需启用服务模式，请在设置中重新配置。",
                        "Unable to start the system service. Continuing without service mode."),
                    10000,
                    forceEvenIfHidingOldUI: true);
            }
        }

        private void MenuViewLogs_Click(object sender, EventArgs e)
        {
            MachineStuff.ShowLogsPage();
        }

        private void MenuAbout_Click(object sender, EventArgs e)
        {
            if (Common.AboutForm == null)
            {
                _ = (Common.AboutForm = new FrmAbout()).ShowDialog();
            }
            else
            {
                Common.AboutForm.Activate();
            }
        }

#if SHOW_ON_WINLOGON
        private void ShowMouseWithoutBordersUiOnWinLogonDesktop(bool initMenuState)
        {
            Common.PaintCount = 0;
            try
            {
                if (initMenuState)
                {
                    HideMenuWhenRunOnLogonDesktop();
                }

#if !USING_FORM
                PaintMyNameOnDesktop();
#else
                if (fLogon == null) fLogon = new frmLogon();
                fLogon.Show();
                fLogon.LabelDesktop.ContextMenuStrip = fLogon.ContextMenuStrip = MainMenu;
#endif
            }
            catch (Exception e)
            {
                Logger.Log(e);
            }
        }

        private void UpdateRestartAsAdminMenuItem()
        {
            if (Program.HasElevatedInputPrivilege() || Common.RunOnLogonDesktop)
            {
                menuRestartAsAdmin.Visible = false;
            }
            else
            {
                menuRestartAsAdmin.Visible = true;
                menuRestartAsAdmin.Text = Loc.T("以管理员身份重启(&A)", "Restart as Administrator (&A)");
                menuRestartAsAdmin.Enabled = true;
                menuRestartAsAdmin.ToolTipText = Loc.T("以管理员权限重新启动，解决游戏、任务管理器等高权限窗口无法点击操作的问题。", "Restart elevated to control games, Task Manager, and other admin windows.");
            }
        }

        private void MenuRestartAsAdmin_Click(object sender, EventArgs e)
        {
            _ = Program.RestartAsAdministrator();
        }

        private void UpdateServiceModeMenuItem()
        {
            if (menuServiceMode == null)
            {
                return;
            }

            if (Common.RunOnLogonDesktop || Setting.Values.AllowServiceModeIsGpoConfigured)
            {
                menuServiceMode.Visible = false;
                return;
            }

            menuServiceMode.Visible = true;
            menuServiceMode.Enabled = true;

            if (!Program.IsRunningAsSystem())
            {
                menuServiceMode.Text = Loc.T("以服务模式重启（支持 UAC）(&V)", "Restart in Service Mode (UAC) (&V)");
                menuServiceMode.ToolTipText = Loc.T(
                    "安装并启动 DWB.Service 以 SYSTEM 权限运行，支持跨屏点击 UAC 弹窗与锁屏界面。",
                    "Install/start DWB.Service as SYSTEM to click UAC prompts and Lock Screen.");
            }
            else
            {
                menuServiceMode.Text = Loc.T("退出服务模式(&V)", "Exit Service Mode (&V)");
                menuServiceMode.ToolTipText = Loc.T(
                    "停止系统服务并以当前用户身份重新启动桌无界。",
                    "Stop service mode and restart as the current user.");
            }
        }

        private void MenuServiceMode_Click(object sender, EventArgs e)
        {
            if (!Program.IsRunningAsSystem())
            {
                if (MessageBox.Show(
                    Loc.T(
                        "启用服务模式将安装/更新 DWB.Service，并以 SYSTEM 权限重启桌无界，以便跨屏点击 UAC 弹窗与锁屏界面。\r\n\r\n现有配对密钥与设备列表将自动保留。是否立即切换？",
                        "Enabling service mode installs/updates DWB.Service and restarts Desk without Borders as SYSTEM so you can click UAC prompts and the Lock Screen.\r\n\r\nYour pairing key and devices will be preserved. Switch now?"),
                    Loc.AppName,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    _ = ServiceModeManager.SwitchToServiceMode(saveSetting: true, exitCurrentOnSuccess: true);
                }
            }
            else
            {
                if (MessageBox.Show(
                    Loc.T(
                        "退出服务模式将停止并卸载 DWB.Service，并以当前用户身份重新启动桌无界。\r\n\r\n现有配对密钥与设备列表将自动保留。是否立即退出服务模式？",
                        "Exiting service mode stops and uninstalls DWB.Service and restarts DWB as the current user.\r\n\r\nYour pairing key and devices will be preserved. Exit service mode now?"),
                    Loc.AppName,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    ServiceModeManager.SwitchToUserMode(uninstallService: true);
                }
            }
        }

        internal void HideMenuWhenRunOnLogonDesktop()
        {
            menuHelp.Visible = false;
            menuGetScreenCapture.Visible = false;
            menuSendScreenCapture.Visible = false;
            toolStripSeparator1.Visible = false;
            toolStripSeparator2.Visible = false;
            menuAbout.Visible = false;
            menuRestartAsAdmin.Visible = false;
            menuServiceMode.Visible = false;
            menuMachineMatrix.Visible = false;
            menuReinstallKeyboardAndMouseHook.Visible = false;
            toolStripMenuItem1.Visible = false;
            toolStripMenuItem2.Visible = false;
            menuExit.Visible = false;
        }
#endif

        private void MainMenu_MouseLeave(object sender, EventArgs e)
        {
#if SHOW_ON_WINLOGON
            if (Common.RunOnLogonDesktop)
            {
                MainMenu.Hide();
                Thread.Sleep(50);
                PaintMyNameOnDesktop();
            }
#endif
        }

        private int colorB = 240;
        private int colorBlueDelta = 5;
        private bool turnedOff = true;

        internal void ShowMessageOnLogonDesktop(bool turnOff)
        {
            if (turnOff && turnedOff)
            {
                colorB = 240;
                colorBlueDelta = 5;
                return;
            }

            turnedOff = false;
            IntPtr hDesktop = NativeMethods.GetDesktopWindow();
            IntPtr hdc = NativeMethods.GetWindowDC(hDesktop);
            int textLengthInPixels;

            if (hdc != IntPtr.Zero)
            {
                NativeMethods.RECT r;
                string machineMatrix = Loc.T(
                    "桌无界 当前处于多播模式（键鼠操作将同步到所有电脑）：",
                    "Desk without Borders is in Broadcast Mode (input sent to all PCs): ");
                r.Top = 0;
                r.Left = Common.ScreenWidth / 5;
                r.Right = Common.ScreenWidth - (Common.ScreenWidth / 5);
                r.Bottom = 20;

                for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
                {
                    string newMachine = MachineStuff.MachineMatrix[i].Trim();

                    if (MachineStuff.MachinePool.TryFindMachineByName(newMachine, out MachineInf inf) && MachinePool.IsAlive(inf))
                    {
                        machineMatrix += "[" + inf.Name.Trim() + "]";
                    }
                }

                if (turnOff)
                {
                    turnedOff = true;
                    colorBlueDelta = -40;
                    colorB = 0;
                }
                else
                {
                    colorBlueDelta = colorB == 255 ? -colorBlueDelta : colorB == 240 ? colorBlueDelta > 0 ? 5 : -40 : colorB == 0 ? -colorBlueDelta : colorBlueDelta;
                    colorB += colorBlueDelta;
                }

                _ = NativeMethods.SetBkColor(hdc, 0);
                _ = NativeMethods.SetTextColor(hdc, colorB << 8);
                _ = NativeMethods.DrawText(hdc, machineMatrix, machineMatrix.Length, ref r, 0x1 | 0x4 | 0x100 | 0x400);
                textLengthInPixels = r.Right - r.Left;
                r.Left = (Common.ScreenWidth - textLengthInPixels) / 2;
                r.Right = r.Left + textLengthInPixels;
                _ = NativeMethods.DrawText(hdc, machineMatrix, machineMatrix.Length, ref r, 0x1 | 0x4 | 0x100);
                _ = NativeMethods.ReleaseDC(hDesktop, hdc);
            }
        }

#if SHOW_ON_WINLOGON
        private const byte MIN_COLOR = 185;
        private const byte MAX_COLOR = 255;
        private const byte MIN_COLOR_DOWN = 10;
        private byte paintColorR = MIN_COLOR;
        private byte paintColorG = MIN_COLOR;
        private byte paintColorB = MIN_COLOR;
        private bool paintColorDown;

        internal void PaintMyNameOnDesktop()
        {
            if (Setting.Values.HideLogonLogo)
            {
                return;
            }

            if (Common.PaintCount > 1500)
            {
                return; // running for 5 mins only
            }

            Common.PaintCount++;
            IntPtr hDesktop = NativeMethods.GetDesktopWindow();
            IntPtr hdc = NativeMethods.GetWindowDC(hDesktop);
            if (hdc != IntPtr.Zero)
            {
                int c;

                // int rv = NativeMethods.DrawText(hdc, Common.BinaryName, 10, ref r, 0);
                for (int i = 0; i < logonLogo.GetUpperBound(0); i++)
                {
                    for (int j = 0; j < logonLogo.GetUpperBound(1); j++)
                    {
                        if (logonLogo[i, j] != -1)
                        {
                            c = logonLogo[i, j];
                            if (c == 0xFFFFFF)
                            {
                                c = (paintColorB << 16) | (paintColorG << 8) | paintColorR;
                            }

                            int rv = (int)NativeMethods.SetPixel(hdc, i, j, (uint)c);
                        }
                    }
                }

                // Common.Log("PaintMyNameOnDesktop: last rv = " + rv.ToString(CultureInfo.CurrentCulture));
                _ = NativeMethods.ReleaseDC(hDesktop, hdc);
            }

            if (!paintColorDown)
            {
                if (paintColorR < MAX_COLOR)
                {
                    paintColorR += MIN_COLOR_DOWN;
                }
                else
                {
                    if (paintColorG < MAX_COLOR)
                    {
                        paintColorG += MIN_COLOR_DOWN;
                    }
                    else
                    {
                        if (paintColorB < MAX_COLOR)
                        {
                            paintColorB += MIN_COLOR_DOWN;
                        }
                        else
                        {
                            paintColorDown = true;
                        }
                    }
                }
            }
            else
            {
                if (paintColorB > MIN_COLOR)
                {
                    paintColorB -= MIN_COLOR_DOWN;
                }
                else
                {
                    if (paintColorR > MIN_COLOR)
                    {
                        paintColorR -= MIN_COLOR_DOWN;
                    }
                    else
                    {
                        if (paintColorG > MIN_COLOR)
                        {
                            paintColorG -= MIN_COLOR_DOWN;
                        }
                        else
                        {
                            paintColorDown = false;
                        }
                    }
                }
            }
        }
#endif

        private void MenuHelp_Click(object sender, EventArgs e)
        {
        }

        internal void MenuReinstallKeyboardAndMouseHook_Click(object sender, EventArgs e)
        {
            Common.DoSomethingInTheInputCallbackThread(() =>
            {
                if (Common.Hook != null)
                {
                    Common.Hook.Stop();
                    Common.Hook = null;
                }

                Common.InputCallbackForm.Close();
                Common.InputCallbackForm = null;
                Program.StartInputCallbackThread();
            });
        }

        private void MenuGenDumpFile_Click(object sender, EventArgs e)
        {
            int l = Setting.Values.DumpObjectsLevel;
            if (l is > 0 and < 10)
            {
                try
                {
                    string logFile = Path.Combine(Common.RunWithNoAdminRight ? Path.GetTempPath() : Path.GetDirectoryName(Application.ExecutablePath), "MagicMouse.log");
                    var log = Logger.DumpObjects(l);
                    File.WriteAllText(logFile, log);
                    if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
                    {
                        _ = MessageBox.Show(Loc.F("已生成诊断日志：{0}", "Diagnostic log created: {0}", logFile), Loc.AppName);
                    }
                    else
                    {
                        Common.ShowToolTip(Loc.F("已生成诊断日志：{0}（路径已复制到剪贴板）。", "Diagnostic log created: {0} (path copied to clipboard).", logFile), 10000);
                        Clipboard.SetText(logFile);
                    }
                }
                catch (Exception ex)
                {
                    _ = MessageBox.Show(ex.Message + "\r\n" + ex.StackTrace, Application.ProductName);
                }
            }
        }

        private void MainMenu_Opening(object sender, CancelEventArgs e)
        {
            UpdateMenu();
            if (_menuLanguage != null)
            {
                _menuLanguage.Visible = !Common.RunOnLogonDesktop;
                SyncLanguageMenuChecks();
            }

            if (menuViewLogs != null)
            {
                menuViewLogs.Visible = !Common.RunOnLogonDesktop;
            }

            if (menuDebugOverlay != null)
            {
                menuDebugOverlay.Visible = Setting.Values.DebugMode && !Common.RunOnLogonDesktop;
                menuDebugOverlay.Checked = FrmDebugOverlay.IsOverlayVisible;
            }

            ThemePalette palette = ThemeManager.Current;
            ApplyMenuTheme(palette);

            try
            {
                DwmHelper.ApplyRoundedCorners(MainMenu.Handle, small: true);
                DwmHelper.ApplyDarkTitleBar(MainMenu.Handle, palette.IsDark);
            }
            catch (Exception ex)
            {
                Logger.LogDebug(ex.Message);
            }
        }
    }
}
