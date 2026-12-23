// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

using Microsoft.PowerToys.Telemetry;

// <summary>
//     Matrix/Settings form.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;

using Clipboard = MouseWithoutBorders.Core.Clipboard;
using Timer = System.Windows.Forms.Timer;

[module: SuppressMessage("Microsoft.Globalization", "CA1300:SpecifyMessageBoxOptions", Scope = "member", Target = "MouseWithoutBorders.frmMatrix.#buttonOK_Click(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmMatrix.#buttonSendHello_Click(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Globalization", "CA1304:SpecifyCultureInfo", Scope = "member", Target = "MouseWithoutBorders.frmMatrix.#frmMatrix_Load(System.Object,System.EventArgs)", MessageId = "System.String.ToLower", Justification = "Dotnet port with style preservation")]

// [module: SuppressMessage("Microsoft.Mobility", "CA1601:DoNotUseTimersThatPreventPowerStateChanges", Scope = "member", Target = "MouseWithoutBorders.frmMatrix.#ChangeUI2OneRow(System.Boolean)")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmMatrix.#logoTimer_Tick(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Usage", "CA2213:DisposableFieldsShouldBeDisposed", Scope = "member", Target = "MouseWithoutBorders.frmMatrix.#Dispose(System.Boolean)", MessageId = "logoBitmap", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Mobility", "CA1601:DoNotUseTimersThatPreventPowerStateChanges", Scope = "member", Target = "MouseWithoutBorders.frmMatrix.#frmMatrix_Shown(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Microsoft.Design", "CA1031:DoNotCatchGeneralExceptionTypes", Scope = "member", Target = "MouseWithoutBorders.frmMatrix.#PaintMyLogo()", Justification = "Dotnet port with style preservation")]
[module: SuppressMessage("Style", "IDE1006:Naming Styles", Scope = "member", Target = "~M:MouseWithoutBorders.FrmMatrix.M_EnabledChanged(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]

namespace MouseWithoutBorders
{
    internal partial class FrmMatrix : System.Windows.Forms.Form, IDisposable
    {
#pragma warning disable CA2213 // Disposing is done by ComponentResourceManager
        private Timer helperTimer;
#pragma warning restore CA2213
        private bool formShown;
        private bool loadingUi;
        private int formOrgHeight;
        private bool matrixOneRow;

        private const string DisabledText = "禁用";

        private static string HotkeyToComboText(Microsoft.PowerToys.Settings.UI.Library.HotkeySettings hotkey)
        {
            if (hotkey == null || hotkey.Code == 0)
            {
                return DisabledText;
            }

            if (hotkey.Code is >= 'A' and <= 'Z')
            {
                return ((char)hotkey.Code).ToString();
            }

            return DisabledText;
        }

        private static Microsoft.PowerToys.Settings.UI.Library.HotkeySettings ComboTextToHotkey(string text, Microsoft.PowerToys.Settings.UI.Library.HotkeySettings existing)
        {
            _ = existing;
            if (string.IsNullOrWhiteSpace(text) || text.Equals(DisabledText, StringComparison.OrdinalIgnoreCase))
            {
                return new Microsoft.PowerToys.Settings.UI.Library.HotkeySettings(false, false, false, false, 0);
            }

            char ch = char.ToUpperInvariant(text.Trim()[0]);
            if (ch is < 'A' or > 'Z')
            {
                return new Microsoft.PowerToys.Settings.UI.Library.HotkeySettings(false, false, false, false, 0);
            }

            return new Microsoft.PowerToys.Settings.UI.Library.HotkeySettings(false, true, true, false, ch);
        }

        private static int EasyMouseToSelectedIndex(int value)
        {
            return (EasyMouseOption)value switch
            {
                EasyMouseOption.Enable => 0,
                EasyMouseOption.Ctrl => 1,
                EasyMouseOption.Shift => 2,
                EasyMouseOption.Disable => 3,
                _ => 0,
            };
        }

        private static EasyMouseOption SelectedIndexToEasyMouse(int index)
        {
            return index switch
            {
                0 => EasyMouseOption.Enable,
                1 => EasyMouseOption.Ctrl,
                2 => EasyMouseOption.Shift,
                3 => EasyMouseOption.Disable,
                _ => EasyMouseOption.Enable,
            };
        }

        internal FrmMatrix()
        {
            InitializeComponent();

            // Keep only shortcuts actively handled by InputHook enabled in standalone build.
            comboBoxShowSettings.Enabled = false;
            comboBoxExitMM.Enabled = false;
            comboBoxScreenCapture.Enabled = false;
            labelShowSettings.Enabled = false;
            labelExitMM.Enabled = false;
            labelScreenCapture.Enabled = false;

            textBoxEnc.Font = new System.Drawing.Font(Control.DefaultFont.Name, 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, 0);

            string privilegeSuffix = Program.IsRunningAsSystem()
                ? " [系统服务]"
                : Program.IsRunningAsAdministrator() ? " [管理员]" : string.Empty;
            Text = "DWB (Desk without Borders) v" + Application.ProductVersion + " - 设置" + privilegeSuffix;
            UpdateElevationStatusUi();
            toolTip.ToolTipTitle = "DWB";
            toolTipManual.ToolTipTitle = "DWB";
            labelExitMM.Text = "退出程序 (已移除)，Ctrl+Alt+Shift+:";
            textBoxMachineName2IP.Text = Setting.Values.Name2IP;
        }

        private void ButtonCancel_Click(object sender, EventArgs e)
        {
            buttonCancel.Enabled = false;
            Close();
            Common.MatrixForm = null;
        }

        private void ButtonOK_Click(object sender, EventArgs e)
        {
            buttonOK.Enabled = false;

            Setting.Values.PauseInstantSaving = true;
            try
            {
                if (!UpdateKey(Regex.Replace(textBoxEnc.Text, @"\s+", string.Empty)))
                {
                    buttonOK.Enabled = true;
                    return;
                }

                string[] st = new string[MachineStuff.MAX_MACHINE];
                for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
                {
                    if (machines[i].MachineEnabled)
                    {
                        for (int j = 0; j < i; j++)
                        {
                            if (st[j].Equals(machines[i].MachineName, StringComparison.OrdinalIgnoreCase))
                            {
                                machines[i].MachineName = string.Empty;
                                machines[i].MachineEnabled = false;
                            }
                        }

                        st[i] = machines[i].MachineName;
                    }
                    else
                    {
                        st[i] = string.Empty;
                    }
                }

                MachineStuff.MachineMatrix = st;
                Setting.Values.MatrixOneRow = matrixOneRow = !checkBoxTwoRow.Checked;
            }
            finally
            {
                Setting.Values.PauseInstantSaving = false;
            }

            Setting.Values.SaveSettings();

            if (!WinAPI.IsCurrentSessionAllowed())
            {
                Program.StartService();
                Common.ShowToolTip("新设置已应用到物理控制台会话！", 3000, ToolTipIcon.Warning, false);
            }
            else
            {
                SocketStuff.ResetClientDiagnostics();
                showInvalidKeyMessage = false;
                InitAndCleanup.ReopenSocketDueToReadError = true;
                Common.ReopenSockets(true);

                for (int i = 0; i < 10; i++)
                {
                    if (Common.AtLeastOneSocketConnected())
                    {
                        Common.MMSleep(0.5);
                        break;
                    }

                    Common.MMSleep(0.2);
                }

                MachineStuff.SendMachineMatrix();
            }

            buttonOK.Enabled = true;
        }

        internal void UpdateKeyTextBox()
        {
            _ = Helper.GetUserName();
            textBoxEnc.Text = Setting.Values.PairingKeyDisplayText;
        }

        internal void RefreshFromSettings()
        {
            if (IsDisposed)
            {
                return;
            }

            matrixOneRow = Setting.Values.MatrixOneRow;
            textBoxMachineName2IP.Text = Setting.Values.Name2IP;
            UpdateKeyTextBox();
            LoadSettingsToUI();
        }

        private void ButtonPairByIp_Click(object sender, EventArgs e)
        {
            PairingManager.ShowIpPairingDialog();
        }

        private void InitAll()
        {
            formOrgHeight = Height;
            matrixOneRow = Setting.Values.MatrixOneRow;
            CreateMachines();
            LoadSettingsToUI();
            UpdateKeyTextBox();
        }

        private void LoadMachines()
        {
            bool meAdded = false;
            string machineName;

            if (MachineStuff.MachineMatrix != null && MachineStuff.MachineMatrix.Length == MachineStuff.MAX_MACHINE)
            {
                Logger.LogDebug("LoadMachines: Machine Matrix: " + string.Join(",", (Setting.Values.MachineMatrixString ?? string.Empty).Split(',').Select(Logger.MaskName)));

                for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
                {
                    machineName = MachineStuff.MachineMatrix[i].Trim();
                    machines[i].MachineName = machineName;

                    if (string.IsNullOrEmpty(machineName))
                    {
                        machines[i].CheckAble = true;
                    }
                    else
                    {
                        machines[i].MachineEnabled = true;
                    }

                    bool found = MachineStuff.MachinePool.TryFindMachineByName(machineName, out MachineInf machineInfo);
                    if (found)
                    {
                        if (machineInfo.Id == Common.MachineID)
                        {
                            machines[i].LocalHost = true;
                            meAdded = true;
                        }
                    }
                }
            }

            if (!meAdded)
            {
                foreach (Machine m in machines)
                {
                    if (string.IsNullOrEmpty(m.MachineName))
                    {
                        m.MachineName = Common.MachineName.Trim();
                        m.LocalHost = true;
                        meAdded = true;
                        break;
                    }
                }
            }
        }

        private void CheckBoxShowKey_CheckedChanged(object sender, EventArgs e)
        {
            textBoxEnc.PasswordChar = checkBoxShowKey.Checked ? (char)0 : '*';
        }

        private void FrmMatrix_Shown(object sender, EventArgs e)
        {
            if (Setting.Values.FirstRun)
            {
                Setting.Values.FirstRun = false;
                Common.ReopenSockets(false);

                /*
                string fireWallLog = Path.GetDirectoryName(Application.ExecutablePath) + "\\FirewallError.log";

                if (File.Exists(fireWallLog))
                {
                    //@"http://bing.com/search?q=Allow+a+program+through+Windows+Firewall"

                    MessageBox.Show(Application.ProductName + " was unable to add itself to the Firewall exception list.\r\n" +
                        "The following application needs to be added to the Firewall exception list:\r\n\r\n" +
                        Application.ExecutablePath +
                        "\r\n\r\nYou can go to bing.com and do a search on" + "\r\n'Allow a program through Windows Firewall' to know how.",
                        Application.ProductName,
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }

                linkLabelHelp_LinkClicked(null, null);
                 * */
            }

            InitAll();

            if (Setting.Values.IsMyKeyRandom)
            {
                Setting.Values.IsMyKeyRandom = false;
                checkBoxShowKey.Checked = true;
            }

            if (helperTimer == null)
            {
                helperTimer = new Timer();
                helperTimer.Interval = 200;
                helperTimer.Tick += new EventHandler(HelperTimer_Tick);
                helperTimer.Start();
            }

            formShown = true;
        }

        private void FrmMatrix_FormClosed(object sender, FormClosedEventArgs e)
        {
            /*
            if (logoTimer != null)
            {
                logoTimer.Stop();
                logoTimer.Dispose();
                logoTimer = null;
            }
             * */

            if (helperTimer != null)
            {
                helperTimer.Stop();
                helperTimer.Dispose();
                helperTimer = null;
            }

            // if (logoBitmap != null) logoBitmap.Dispose();
            Common.MatrixForm = null;
        }

        private int pivot;
        private Bitmap logoBitmap;

        private void PaintMyLogo()
        {
            if (!Visible || !(tabControlSetting.SelectedTab == tabPageAdvancedSettings))
            {
                return;
            }

            uint rv = 0;
            try
            {
                Color c;
                uint cl;
                double dC;
                logoBitmap ??= new Bitmap(pictureBoxMouseWithoutBorders0.BackgroundImage);
                int bWidth = logoBitmap.Width;
                int bHeight = logoBitmap.Height;
                double dx = (double)pictureBoxMouseWithoutBorders.Width / bWidth;
                double dy = (double)pictureBoxMouseWithoutBorders.Height / bHeight;

                IntPtr hdc = NativeMethods.GetWindowDC(pictureBoxMouseWithoutBorders.Handle);
                for (int i = 0; i < bWidth; i++)
                {
                    for (int j = 0; j < bHeight; j++)
                    {
                        c = logoBitmap.GetPixel(i, j);

                        // c.G > 245
                        if (c.R < 240 && c.B < 240)
                        {
                            dC = Math.Abs(pivot - i);
                            if (bWidth - pivot + i < dC)
                            {
                                dC = bWidth - pivot + i;
                            }

                            if (bWidth - i + pivot < dC)
                            {
                                dC = bWidth - i + pivot;
                            }

                            dC /= bWidth;

                            // c = Color.FromArgb(80, (int)(255 - 255 * dC), 80);
                            cl = (160 << 16) | ((uint)(255 - (255 * dC)) << 8) | 160;

                            // Using GDI SetPixel so we dont have to assign the image later on
                            // b.SetPixel(i, j, c);
                            rv = NativeMethods.SetPixel(hdc, (int)(i * dx), (int)(j * dy), cl);
                        }
                    }
                }

                // Image im = pictureBoxMouseWithoutBorders.BackgroundImage;
                // pictureBoxMouseWithoutBorders.BackgroundImage = b;
                // if (im != null) im.Dispose();
                rv = (uint)NativeMethods.ReleaseDC(pictureBoxMouseWithoutBorders.Handle, hdc);
                pivot = (pivot + 5) % bWidth;
            }
            catch (Exception ee)
            {
                Logger.Log(ee);
                Logger.Log(rv.ToString(CultureInfo.CurrentCulture));
            }
        }

        private void AddNewMachine()
        {
            string newMachine;
            Machine unUsedMachine;

            foreach (MachineInf inf in MachineStuff.MachinePool.ListAllMachines())
            {
                bool found = false;
                unUsedMachine = null;
                newMachine = inf.Name.Trim();
                foreach (Machine m in machines)
                {
                    if (m.MachineName.Equals(
                        newMachine,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                    }
                    else if (unUsedMachine == null && string.IsNullOrEmpty(m.MachineName.Trim()))
                    {
                        unUsedMachine = m;
                    }
                }

                if (!found && unUsedMachine != null)
                {
                    unUsedMachine.MachineName = newMachine;
                }
            }
        }

        private int helperTimerCounter;
        private bool showInvalidKeyMessage;

        private void HelperTimer_Tick(object sender, EventArgs e)
        {
            string keyNotMatchedMachines = string.Empty;

            if (Setting.Values.Changed)
            {
                Setting.Values.Changed = false;
                matrixOneRow = Setting.Values.MatrixOneRow;
                textBoxMachineName2IP.Text = Setting.Values.Name2IP;
                UpdateKeyTextBox();
                LoadSettingsToUI();

                /*
                if (!Common.InMachineMatrix(Common.MachineName))
                {
                    foreach (Machine m in machines)
                    {
                        if (!m.LocalHost)
                        {
                            m.MachineEnabled = false;
                        }
                    }
                }
                 * */
            }

            helperTimerCounter++;

            // 1 sec
            if (helperTimerCounter % 5 == 0)
            {
                int targetEasyMouseIdx = EasyMouseToSelectedIndex(Setting.Values.EasyMouse);
                if (comboBoxEasyMouseOption.SelectedIndex != targetEasyMouseIdx)
                {
                    loadingUi = true;
                    comboBoxEasyMouseOption.SelectedIndex = targetEasyMouseIdx;
                    loadingUi = false;
                }

                if (!textBoxMachineName2IP.Text.Equals(Setting.Values.Name2IP, StringComparison.OrdinalIgnoreCase))
                {
                    Setting.Values.Name2IP = textBoxMachineName2IP.Text;
                }

                // 2 times
                if (helperTimerCounter < 15)
                {
                    Common.SendHello();
                }

                AddNewMachine();
            }

            // NOTE(@yuyoyuppe): this option is deprecated
            // checkBoxVKMap.Checked = Setting.Values.UseVKMap;
            foreach (Machine m in machines)
            {
                if (m.StatusClient != SocketStatus.NA)
                {
                    m.StatusClient = SocketStatus.NA;
                }

                if (m.StatusServer != SocketStatus.NA)
                {
                    m.StatusServer = SocketStatus.NA;
                }
            }

            SocketStuff sk = Common.Sk;

            if (sk != null)
            {
                lock (sk.TcpSocketsLock)
                {
                    if (sk.TcpSockets != null)
                    {
                        foreach (TcpSk t in sk.TcpSockets)
                        {
                            if (t.Status == SocketStatus.InvalidKey)
                            {
                                keyNotMatchedMachines += string.Format(CultureInfo.CurrentCulture, "[{0}]", t.MachineName);
                            }

                            foreach (Machine m in machines)
                            {
                                if (m.MachineEnabled)
                                {
                                    if (m.MachineName.Equals(t.MachineName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        if (t.IsClient)
                                        {
                                            if (t.Status > m.StatusClient)
                                            {
                                                m.StatusClient = t.Status;
                                            }
                                        }
                                        else
                                        {
                                            if (t.Status > m.StatusServer)
                                            {
                                                m.StatusServer = t.Status;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            if (SocketStuff.InvalidKeyFound)
            {
                if (!showInvalidKeyMessage)
                {
                    showInvalidKeyMessage = true;

                    Common.ShowToolTip(
                        "安全密钥不匹配。\r\n请确认所有电脑输入了完全相同的密钥，\r\n并且运行的是同一版本的 DWB。\r\n" + keyNotMatchedMachines + "\r\n当前版本：v" + Application.ProductVersion,
                        20000,
                        ToolTipIcon.Warning,
                        Setting.Values.ShowClipNetStatus);
                }
            }
            else
            {
                showInvalidKeyMessage = false;
            }

            PaintMyLogo();
        }

        private void ShowKeyErrorMsg(string msg)
        {
            Common.ShowToolTip(msg, 10000, ToolTipIcon.Error, false);
            _ = textBoxEnc.Focus();
            textBoxEnc.SelectAll();
        }

        private bool UpdateKey(string newKey)
        {
            if (!Encryption.IsKeyValid(newKey, out string rv))
            {
                ShowKeyErrorMsg(rv);
                return false;
            }

            if (!string.Equals(newKey, Encryption.MyKey, StringComparison.Ordinal) ||
                !string.Equals(newKey, Setting.Values.PairingKeyDisplayText, StringComparison.Ordinal))
            {
                Setting.Values.MyKey = newKey;
                Encryption.MyKey = newKey;
                Encryption.GeneratedKey = true;
            }

            Encryption.MagicNumber = Encryption.Get24BitHash(Encryption.MyKey);
            return true;
        }

        private readonly Machine[] machines = new Machine[MachineStuff.MAX_MACHINE];
        private Machine dragDropMachine;
        private Machine desMachine;
        private Machine desMachineX;
        private Machine desMachineY;
        private Machine oldDesMachine;
        private Point desMachinePos;
        private Point oldDesMachinePos;

        private void CreateMachines()
        {
            for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
            {
                Machine m = new();
                m.MouseDown += Machine_MouseDown;
                m.EnabledChanged += new EventHandler(M_EnabledChanged);
                m.Parent = groupBoxMachineMatrix;
                m.MachineEnabled = false;
                machines[i] = m;
            }

            FrmMatrix_Resize(this, EventArgs.Empty);
            ArrangeMachines();
        }

        private void ArrangeMachines()
        {
            Height = matrixOneRow ? formOrgHeight : formOrgHeight + 60;
            int dx = (groupBoxMachineMatrix.Width - 40) / 4;
            int yOffset = groupBoxMachineMatrix.Height / 3;

            for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
            {
                machines[i].Left = matrixOneRow ? 22 + (i * dx) : 22 + dx + ((i % 2) * dx);
                machines[i].Top = matrixOneRow ? yOffset : (yOffset / 2) + (i / 2 * (machines[i].Width + 2));
                machines[i].Visible = true;
            }
        }

        private void M_EnabledChanged(object sender, EventArgs e)
        {
            Machine m = sender as Machine;

            SocketStuff sk = Common.Sk;

            if (!m.MachineEnabled && sk != null)
            {
                lock (sk.TcpSocketsLock)
                {
                    if (sk.TcpSockets != null)
                    {
                        foreach (TcpSk t in sk.TcpSockets)
                        {
                            if (t.MachineName != null && t.MachineName.Equals(m.MachineName.Trim(), StringComparison.OrdinalIgnoreCase))
                            {
                                t.Status = SocketStatus.NA;
                            }
                        }
                    }
                }
            }
        }

        private void Machine_MouseDown(object sender, MouseEventArgs e)
        {
            oldDesMachine = desMachine = dragDropMachine = sender as Machine;
            desMachinePos.X = desMachine.Left;
            desMachinePos.Y = desMachine.Top;
            oldDesMachinePos.X = oldDesMachine.Left;
            oldDesMachinePos.Y = oldDesMachine.Top;

            dragDropMachineOrgX = dragDropMachine.Left;
            dragDropMachineOrgY = dragDropMachine.Top;
            dragDropMachine.BringToFront();
            _ = DoDragDrop(dragDropMachine, DragDropEffects.Move);
        }

        private int startX;
        private int startY;
        private int dragDropMachineOrgX;
        private int dragDropMachineOrgY;

        private void Form_DragEnter(object sender, DragEventArgs e)
        {
            startX = e.X;
            startY = e.Y;
            e.Effect = DragDropEffects.Move;
        }

        private bool IsOnSameRow(Machine m1, Machine m2)
        {
            return matrixOneRow || (m1 == dragDropMachine ? desMachinePos.Y : m1.Top) == m2.Top;
        }

        private bool IsOnSameCol(Machine m1, Machine m2)
        {
            return !matrixOneRow && (m1 == dragDropMachine ? desMachinePos.X : m1.Left) == m2.Left;
        }

        private long lastMove;

        private void Form_DragOver(object sender, DragEventArgs e)
        {
            if (dragDropMachine == null)
            {
                return;
            }

            e.Effect = DragDropEffects.Move;

            dragDropMachine.Left = dragDropMachineOrgX + (e.X - startX);
            dragDropMachine.Top = dragDropMachineOrgY + (e.Y - startY);

            /*
            dragDropMachine.Left = e.X - dragDropMachine.MouseDownPos.X - Left - 3
                - groupBoxMachineMatrix.Left - tabControlSetting.Left;
            dragDropMachine.Top = e.Y - dragDropMachine.MouseDownPos.Y - Top - 25
                - groupBoxMachineMatrix.Top - tabControlSetting.Top;
             * */

            if (!matrixOneRow && Common.GetTick() - lastMove < 500)
            {
                return;
            }

            int minX = Math.Abs(dragDropMachine.Left - desMachinePos.X);
            int minY = Math.Abs(dragDropMachine.Top - desMachinePos.Y);

            desMachineX = desMachineY = desMachine;

            for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
            {
                if (machines[i] == dragDropMachine)
                {
                    continue;
                }

                if (IsOnSameRow(oldDesMachine, machines[i]))
                {
                    if (minX > Math.Abs(dragDropMachine.Left - machines[i].Left))
                    {
                        minX = Math.Abs(dragDropMachine.Left - machines[i].Left);
                        desMachineX = machines[i];
                    }
                }

                if (IsOnSameCol(oldDesMachine, machines[i]))
                {
                    if (minY > Math.Abs(dragDropMachine.Top - machines[i].Top))
                    {
                        minY = Math.Abs(dragDropMachine.Top - machines[i].Top);
                        desMachineY = machines[i];
                    }
                }
            }

            oldDesMachine = desMachine;
            desMachine = desMachineY == oldDesMachine ? desMachineX : desMachineX == oldDesMachine ? desMachineY : minX < minY ? desMachineX : desMachineY;

            if (desMachine != oldDesMachine)
            {
                oldDesMachinePos.X = desMachinePos.X;
                desMachinePos.X = desMachine.Left;

                oldDesMachinePos.Y = desMachinePos.Y;
                desMachinePos.Y = desMachine.Top;

                desMachine.Left = oldDesMachinePos.X;
                desMachine.Top = oldDesMachinePos.Y;

                desMachine = dragDropMachine;

                lastMove = Common.GetTick();
            }
        }

        private void Form_DragDrop(object sender, DragEventArgs e)
        {
            if (desMachine != null)
            {
                dragDropMachine.Left = desMachinePos.X;
                dragDropMachine.Top = desMachinePos.Y;

                Machine tmp;
                for (int i = 0; i < MachineStuff.MAX_MACHINE - 1; i++)
                {
                    for (int j = 0; j < MachineStuff.MAX_MACHINE - 1 - i; j++)
                    {
                        if (machines[j + 1].Top < machines[j].Top || (machines[j + 1].Top == machines[j].Top && machines[j + 1].Left < machines[j].Left))
                        {
                            tmp = machines[j];
                            machines[j] = machines[j + 1];
                            machines[j + 1] = tmp;
                        }
                    }
                }
            }
        }

        private void FrmMatrix_DragLeave(object sender, EventArgs e)
        {
            Form_DragDrop(sender, null);
            InputSimulation.MouseUp();
        }

        private void LoadSettingsToUI()
        {
            checkBoxCircle.Checked = Setting.Values.MatrixCircle;
            checkBoxTwoRow.Checked = !matrixOneRow;
            checkBoxBlockMouseAtCorners.Checked = Setting.Values.BlockMouseAtCorners;
            checkBoxDrawMouse.Checked = Setting.Values.DrawMouse;
            checkBoxReverseLookup.Checked = Setting.Values.ReverseLookup;
            checkBoxSameSubNet.Checked = Setting.Values.SameSubNetOnly;

            // NOTE(@yuyoyuppe): this option is deprecated
            // checkBoxVKMap.Checked = Setting.Values.UseVKMap;
            foreach (Machine m in machines)
            {
                m.MachineName = string.Empty;
                m.MachineEnabled = false;
                m.LocalHost = false;
            }

            LoadMachines();
        }

        internal static readonly string[] Separator = new string[] { "\r\n" };

        internal void ShowTip(ToolTipIcon icon, string text, int duration)
        {
            int x = 0;
            text += "\r\n ";
            int y = (-text.Split(Separator, StringSplitOptions.None).Length * 15) - 30;

            toolTipManual.Hide(this);

            toolTipManual.ToolTipIcon = icon;
            toolTipManual.Show(text, this, x, y, duration);
        }

        private void LinkLabelHelp_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            linkLabelHelp.Enabled = false;
            linkLabelHelp.Enabled = true;
        }

        private void CheckBoxShareClipboard_CheckedChanged(object sender, EventArgs e)
        {
            Setting.Values.ShareClipboard = checkBoxShareClipboard.Checked;

            checkBoxTransferFile.Enabled = checkBoxTransferFile.Checked = Setting.Values.ShareClipboard;

            ShowUpdateMessage();
        }

        private void CheckBoxTransferFile_CheckedChanged(object sender, EventArgs e)
        {
            Setting.Values.TransferFile = checkBoxTransferFile.Checked;

            ShowUpdateMessage();

            Clipboard.HasSwitchedMachineSinceLastCopy = true;
        }

        private void CheckBoxDisableCAD_CheckedChanged(object sender, EventArgs e)
        {
            if (!Common.RunWithNoAdminRight)
            {
                Helper.ApplyCADSetting();
                ShowUpdateMessage();
            }
        }

        private void FrmMatrix_Load(object sender, EventArgs e)
        {
            if (Common.RunWithNoAdminRight)
            {
                checkBoxDisableCAD.Enabled = false;
                checkBoxHideLogo.Enabled = false;
            }

            loadingUi = true;
            try
            {
                // Disable checkboxes of settings that are not supported in PowerToys MWB core
                checkBoxDisableCAD.Enabled = false;
                checkBoxDisableCAD.Text = checkBoxDisableCAD.Text + " (暂不支持)";
                checkBoxHideLogo.Enabled = false;
                checkBoxHideLogo.Text = checkBoxHideLogo.Text + " (暂不支持)";
                checkBoxSendLog.Enabled = false;
                checkBoxSendLog.Text = checkBoxSendLog.Text + " (暂不支持)";

                checkBoxShareClipboard.Checked = Setting.Values.ShareClipboard;

                if (!Setting.Values.ShareClipboard)
                {
                    checkBoxTransferFile.Enabled = checkBoxTransferFile.Checked = false;
                }
                else
                {
                    checkBoxTransferFile.Checked = Setting.Values.TransferFile;
                }

                checkBoxDisableCAD.Checked = Setting.Values.DisableCAD;
                checkBoxHideLogo.Checked = Setting.Values.HideLogonLogo;
                checkBoxHideMouse.Checked = Setting.Values.HideMouse;
                checkBoxBlockScreenSaver.Checked = Setting.Values.BlockScreenSaver;
                checkBoxMouseMoveRelatively.Checked = Setting.Values.MoveMouseRelatively;
                checkBoxClipNetStatus.Checked = Setting.Values.ShowClipNetStatus;
                checkBoxSendLog.Checked = Setting.Values.SendErrorLogV2;
                checkBoxRunAsAdmin.Checked = Setting.Values.RunAsAdministrator;

                if (Setting.Values.HotKeySwitchMachine == (int)VK.F1)
                {
                    radioButtonF1.Checked = true;
                }
                else if (Setting.Values.HotKeySwitchMachine == '1')
                {
                    radioButtonNum.Checked = true;
                }
                else
                {
                    radioButtonDisable.Checked = true;
                }

                comboBoxShowSettings.Text = DisabledText;
                comboBoxExitMM.Text = DisabledText;
                comboBoxLockMachine.Text = HotkeyToComboText(Setting.Values.HotKeyLockMachine);
                comboBoxReconnect.Text = HotkeyToComboText(Setting.Values.HotKeyReconnect);
                comboBoxSwitchToAllPC.Text = HotkeyToComboText(Setting.Values.HotKeySwitch2AllPC);
                comboBoxEasyMouseOption.SelectedIndex = EasyMouseToSelectedIndex(Setting.Values.EasyMouse);
                comboBoxEasyMouse.Text = HotkeyToComboText(Setting.Values.HotKeyToggleEasyMouse);
            }
            finally
            {
                loadingUi = false;
            }

            // Apply policy configuration on UI elements
            // Has to be the last action
            if (Setting.Values.ShareClipboardIsGpoConfigured)
            {
                checkBoxShareClipboard.Enabled = false;
                checkBoxShareClipboard.Text += " [Managed]";

                // transfer file setting depends on clipboard sharing
                checkBoxTransferFile.Enabled = false;
            }

            if (Setting.Values.TransferFileIsGpoConfigured)
            {
                checkBoxTransferFile.Enabled = false;
                checkBoxTransferFile.Text += " [Managed]";
            }

            if (Setting.Values.BlockScreenSaverIsGpoConfigured)
            {
                checkBoxBlockScreenSaver.Enabled = false;
                checkBoxBlockScreenSaver.Text += " [Managed]";
            }

            if (Setting.Values.SameSubNetOnlyIsGpoConfigured)
            {
                checkBoxSameSubNet.Enabled = false;
                checkBoxSameSubNet.Text += " [Managed]";
            }

            if (Setting.Values.ReverseLookupIsGpoConfigured)
            {
                checkBoxReverseLookup.Enabled = false;
                checkBoxReverseLookup.Text += " [Managed]";
            }

            if (Setting.Values.Name2IpIsGpoConfigured)
            {
                textBoxMachineName2IP.Enabled = false;
                groupBoxDNS.ForeColor = Color.DimGray;
                groupBoxDNS.Text += " [Managed]";
            }

            if (Setting.Values.Name2IpPolicyListIsGpoConfigured)
            {
                pictureBoxMouseWithoutBorders.Visible = false;
                groupBoxName2IPPolicyList.Visible = true;
                textBoxMachineName2IPPolicyList.Visible = true;
                textBoxMachineName2IPPolicyList.Text = Setting.Values.Name2IpPolicyList;
            }
        }

        private void RadioButton_CheckedChanged(object sender, EventArgs e)
        {
            RadioButton r = sender as RadioButton;

            if (r.Checked)
            {
                Setting.Values.HotKeySwitchMachine = sender.Equals(radioButtonF1) ? (int)VK.F1 : sender.Equals(radioButtonNum) ? '1' : 0;

                ShowUpdateMessage();
            }
        }

        private void ComboBoxShowSettings_TextChanged(object sender, EventArgs e)
        {
            ShowUpdateMessage();
        }

        private void ComboBoxExitMM_TextChanged(object sender, EventArgs e)
        {
            ShowUpdateMessage();
        }

        private void ComboBoxLockMachine_TextChanged(object sender, EventArgs e)
        {
            if (loadingUi)
            {
                return;
            }

            Setting.Values.HotKeyLockMachine = ComboTextToHotkey(comboBoxLockMachine.Text, Setting.Values.HotKeyLockMachine);
            Setting.Values.SaveSettings();
            ShowUpdateMessage();
        }

        private void ComboBoxSwitchToAllPC_TextChanged(object sender, EventArgs e)
        {
            if (loadingUi)
            {
                return;
            }

            Setting.Values.HotKeySwitch2AllPC = ComboTextToHotkey(comboBoxSwitchToAllPC.Text, Setting.Values.HotKeySwitch2AllPC);
            Setting.Values.SaveSettings();
            ShowUpdateMessage();
        }

        private void CheckBoxHideLogo_CheckedChanged(object sender, EventArgs e)
        {
            ShowUpdateMessage();
        }

        private void ShowUpdateMessage()
        {
            if (!formShown)
            {
                return;
            }

            foreach (Control c in tabPageOther.Controls)
            {
                if (c != groupBoxShortcuts)
                {
                    c.Enabled = false;
                }
            }

            foreach (Control c in groupBoxShortcuts.Controls)
            {
                if (c != pictureBoxMouseWithoutBorders)
                {
                    c.Enabled = false;
                }
            }

            for (int i = 0; i < 3; i++)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }

            foreach (Control c in tabPageOther.Controls)
            {
                if (c != groupBoxShortcuts)
                {
                    c.Enabled = true;
                }
            }

            foreach (Control c in groupBoxShortcuts.Controls)
            {
                if (c != pictureBoxMouseWithoutBorders && c != comboBoxExitMM && c != comboBoxShowSettings && c != comboBoxScreenCapture
                    && c != labelExitMM && c != labelShowSettings && c != labelScreenCapture)
                {
                    c.Enabled = true;
                }
            }
        }

        private void CheckBoxBlockScreenSaver_CheckedChanged(object sender, EventArgs e)
        {
            Setting.Values.BlockScreenSaver = checkBoxBlockScreenSaver.Checked;
            ShowUpdateMessage();
        }

        private void ComboBoxReconnect_TextChanged(object sender, EventArgs e)
        {
            if (loadingUi)
            {
                return;
            }

            Setting.Values.HotKeyReconnect = ComboTextToHotkey(comboBoxReconnect.Text, Setting.Values.HotKeyReconnect);
            Setting.Values.SaveSettings();
            ShowUpdateMessage();
        }

        private void CheckBoxCircle_CheckedChanged(object sender, EventArgs e)
        {
            if (Setting.Values.MatrixCircle != checkBoxCircle.Checked)
            {
                Setting.Values.MatrixCircle = checkBoxCircle.Checked;
                ShowUpdateMessage();
                MachineStuff.SendMachineMatrix();
            }
        }

        private void CheckBoxBlockMouseAtCorners_CheckedChanged(object sender, EventArgs e)
        {
            Setting.Values.BlockMouseAtCorners = checkBoxBlockMouseAtCorners.Checked;
            ShowUpdateMessage();
        }

        private void CheckBoxHideMouse_CheckedChanged(object sender, EventArgs e)
        {
            Setting.Values.HideMouse = checkBoxHideMouse.Checked;
            ShowUpdateMessage();
        }

        private void ComboBoxEasyMouseOption_TextChanged(object sender, EventArgs e)
        {
            if (loadingUi || comboBoxEasyMouseOption.SelectedIndex < 0)
            {
                return;
            }

            int oldEasyMouseOption = Setting.Values.EasyMouse;
            Setting.Values.EasyMouse = (int)SelectedIndexToEasyMouse(comboBoxEasyMouseOption.SelectedIndex);

            if (oldEasyMouseOption != Setting.Values.EasyMouse)
            {
                ShowUpdateMessage();
            }
        }

        private void ComboBoxEasyMouse_TextChanged(object sender, EventArgs e)
        {
            if (loadingUi)
            {
                return;
            }

            Setting.Values.HotKeyToggleEasyMouse = ComboTextToHotkey(comboBoxEasyMouse.Text, Setting.Values.HotKeyToggleEasyMouse);
            Setting.Values.SaveSettings();
            ShowUpdateMessage();
        }

        private void CheckBoxMouseMoveRelatively_CheckedChanged(object sender, EventArgs e)
        {
            Setting.Values.MoveMouseRelatively = checkBoxMouseMoveRelatively.Checked;
            ShowUpdateMessage();
        }

        private void CheckBoxDrawMouse_CheckedChanged(object sender, EventArgs e)
        {
            if (!(Setting.Values.DrawMouse = checkBoxDrawMouse.Checked))
            {
                CustomCursor.ShowFakeMouseCursor(int.MinValue, int.MinValue);
            }

            ShowUpdateMessage();
        }

        private void CheckBoxTwoRow_CheckedChanged(object sender, EventArgs e)
        {
            matrixOneRow = !checkBoxTwoRow.Checked;
            ArrangeMachines();
        }

        private void ButtonNewKey_Click(object sender, EventArgs e)
        {
            string message = "确定要生成新的安全密钥吗？\r\n" +
                "（生成后需要在其他所有电脑上重新输入此密钥以恢复连接。）";

            if (MessageBox.Show(message, "DWB", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            {
                var key = Encryption.CreateRandomKey();
                Setting.Values.PauseInstantSaving = true;
                try
                {
                    Setting.Values.MyKey = key;
                    Encryption.MyKey = key;
                    Encryption.MagicNumber = Encryption.Get24BitHash(key);
                    textBoxEnc.Text = Encryption.MyKey;
                    checkBoxShowKey.Checked = true;
                    Encryption.GeneratedKey = true;
                }
                finally
                {
                    Setting.Values.PauseInstantSaving = false;
                }

                ButtonOK_Click(null, null);
                Common.ShowToolTip("已生成新的安全密钥，请同步更新其他电脑上的密钥。", 10000, ToolTipIcon.Info, false);
            }
        }

        private void CheckBoxClipNetStatus_CheckedChanged(object sender, EventArgs e)
        {
            Setting.Values.ShowClipNetStatus = checkBoxClipNetStatus.Checked;
            ShowUpdateMessage();
        }

        private void CheckBoxSendLog_CheckedChanged(object sender, EventArgs e)
        {
            ShowUpdateMessage();
        }

        private void UpdateElevationStatusUi()
        {
            if (Program.HasElevatedInputPrivilege())
            {
                linkLabelRestartAsAdmin.Text = Program.IsRunningAsSystem()
                    ? "当前：系统服务权限（支持高权限窗口）"
                    : "当前：管理员权限（支持高权限窗口）";
                linkLabelRestartAsAdmin.LinkArea = new LinkArea(0, 0);
                linkLabelRestartAsAdmin.LinkColor = Color.DarkGreen;
                linkLabelRestartAsAdmin.ForeColor = Color.DarkGreen;
                linkLabelRestartAsAdmin.Enabled = false;
            }
            else
            {
                linkLabelRestartAsAdmin.Text = "当前：普通权限（点击以管理员身份重启）";
                linkLabelRestartAsAdmin.LinkArea = new LinkArea(8, 10);
                linkLabelRestartAsAdmin.Enabled = true;
            }
        }

        private void CheckBoxRunAsAdmin_CheckedChanged(object sender, EventArgs e)
        {
            if (loadingUi)
            {
                return;
            }

            Setting.Values.RunAsAdministrator = checkBoxRunAsAdmin.Checked;
            Setting.Values.SaveSettings();
            ShowUpdateMessage();

            if (checkBoxRunAsAdmin.Checked && !Program.HasElevatedInputPrivilege())
            {
                if (MessageBox.Show(
                    "已开启「以管理员身份运行」。\r\n是否立即以管理员身份重新启动，使游戏、任务管理器等高权限窗口控制立即生效？",
                    "DWB",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    _ = Program.RestartAsAdministrator();
                }
            }
        }

        private void LinkLabelRestartAsAdmin_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            _ = Program.RestartAsAdministrator();
        }

        private void FrmMatrix_Resize(object sender, EventArgs e)
        {
            if (WindowState != FormWindowState.Minimized)
            {
                groupBoxMachineMatrix.Top = groupBoxKeySetup.Top + groupBoxKeySetup.Height + 10;
                groupBoxMachineMatrix.Height = ClientSize.Height - groupBoxKeySetup.Height - (int)(buttonOK.Height * 3.5);
                checkBoxTwoRow.Top = groupBoxMachineMatrix.Height - (int)(checkBoxTwoRow.Height * 1.4);
                buttonOK.Top = groupBoxMachineMatrix.Bottom + (int)(buttonOK.Height * 0.3);
                buttonCancel.Top = groupBoxMachineMatrix.Bottom + (int)(buttonCancel.Height * 0.3);
                buttonPairByIp.Top = buttonOK.Top;
                groupBoxShortcuts.Height = ClientSize.Height - groupBoxOtherOptions.Bottom - 40;
                groupBoxDNS.Height = ClientSize.Height - pictureBoxMouseWithoutBorders.Height - textBoxDNS.Height - 70;
            }
        }

        private void CheckBoxReverseLookup_CheckedChanged(object sender, EventArgs e)
        {
            Setting.Values.ReverseLookup = checkBoxReverseLookup.Checked;
            ShowUpdateMessage();
        }

        private void CheckBoxVKMap_CheckedChanged(object sender, EventArgs e)
        {
            // NOTE(@yuyoyuppe): this option is deprecated
            // Setting.Values.UseVKMap = checkBoxVKMap.Checked;
            ShowUpdateMessage();
        }

        private void LinkLabelMiniLog_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            string miniLog = Helper.GetMiniLog(new[] { groupBoxOtherOptions.Controls, groupBoxShortcuts.Controls });

            Clipboard.SetText(miniLog);
            Common.ShowToolTip("精简日志已复制到剪贴板。", 30000, ToolTipIcon.Info, false);
        }

        private void ComboBoxScreenCapture_TextChanged(object sender, EventArgs e)
        {
            ShowUpdateMessage();
        }

        private void LinkLabelReConfigure_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            string message = "警告：此操作将清空计算机矩阵，并重新运行首次安装配置向导。\r\n";
            message += "请在需要互联的电脑上分别打开向导：第一台或任意一台电脑都可直接输入对方局域网 IP 发起配对并确认，也可选择手动密钥配对。\r\n\r\n";
            message += "确定要继续吗？";

            if (MessageBox.Show(message, "DWB", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == System.Windows.Forms.DialogResult.Yes)
            {
                PowerToysTelemetry.Log.WriteEvent(new MouseWithoutBorders.Telemetry.MouseWithoutBordersOldUIReconfigureEvent());
                ButtonCancel_Click(this, new EventArgs());
                Setting.Values.PauseInstantSaving = true;
                try
                {
                    Setting.Values.FirstRun = true;
                    Setting.Values.EasyMouse = (int)EasyMouseOption.Enable;
                    MachineStuff.ClearComputerMatrix();
                }
                finally
                {
                    Setting.Values.PauseInstantSaving = false;
                }

                Setting.Values.SaveSettings();
                MachineStuff.ShowSetupForm(reopenSockets: true, clearMatrix: true);
            }
        }

        private void CheckBoxSameSubNet_CheckedChanged(object sender, EventArgs e)
        {
            Setting.Values.SameSubNetOnly = checkBoxSameSubNet.Checked;
            ShowUpdateMessage();
        }

#if USE_TO_CREATE_LOGO_BITMAP
        private void PaintMyLogo()
        {
            Graphics g = Graphics.FromHwnd(this.Handle);
            Font font = new Font("Chiller", 40);
            g.DrawString(Common.BinaryName, font, Brushes.Lime, comboBoxIPs.Right + 50, comboBoxIPs.Bottom - 5);

            Bitmap b = new Bitmap(220, 100);
            Graphics g2 = Graphics.FromImage(b);
            g2.FillRectangle(Brushes.WhiteSmoke, 0, 0, 220, 100);
            g2.DrawString(Common.BinaryName, font, Brushes.Lime, 0, 0);
            b.Save("c:\\zzz.bmp");
            string p = "";
            Color c;
            int l = 0;
            for (int i = 0; i < b.Width; i++)
            {
                for (int j = 0; j < b.Height; j++)
                {
                    c = b.GetPixel(i, j);
                    if (c.G > 0)
                    {
                        p += "{" + i + "," + j + "},";
                        l++;
                    }
                }
                p += "\r\n";
            }
            //File.WriteAllText("c:\\zzz.txt", l + ":" + p, Encoding.Unicode);
            b.Dispose();
            g2.Dispose();
        }
#endif
    }
}
