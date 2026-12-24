// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    public partial class SetupPage1 : SettingsFormPage
    {
        private static string _lastTargetHost = string.Empty;
        private readonly Timer _statusTimer;
        private string _primaryIp;
        private int _copyFeedbackTicks;

        internal override int WizardStepIndex => 1;

        public SetupPage1()
            : this(restorePreviousTarget: false)
        {
        }

        public SetupPage1(bool restorePreviousTarget)
        {
            InitializeComponent();

            ApplyLanguage();
            TargetIpField.Text = restorePreviousTarget ? (_lastTargetHost ?? string.Empty) : string.Empty;
            UpdateTargetValidation();
            RefreshLocalInfo();

            _statusTimer = new Timer { Interval = 1000 };
            _statusTimer.Tick += StatusTimerTick;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            PairingManager.EnsureLocalKeyReady();
            if (Common.Sk == null)
            {
                Common.ReopenSockets(false);
            }

            RefreshLocalInfo();
            _statusTimer.Start();
            _ = TargetIpField.Focus();
        }

        public override void OnPageClosing()
        {
            _statusTimer?.Stop();
            _statusTimer?.Dispose();
            base.OnPageClosing();
        }

        internal override void ApplyTheme(ThemePalette palette)
        {
            base.ApplyTheme(palette);
            UpdateTargetValidation();
            RefreshLocalInfo();
        }

        internal override void ApplyLanguage()
        {
            base.ApplyLanguage();
            titleLabel.Text = Loc.T("快速配对电脑", "Quick Pair PC");
            subtitleLabel.Text = Loc.T("输入对方局域网 IP 即可配对，无需复制安全密钥", "Enter the peer's LAN IP to pair without copying keys");
            localInfoCaptionLabel.Text = Loc.T("本机信息（可告知对方用于发起配对）", "This PC (share with peer to pair)");
            targetCaptionLabel.Text = Loc.T("输入对方电脑的局域网 IP 地址主动配对", "Enter peer PC's LAN IP address to pair");
            TargetIpField.PlaceholderText = Loc.T("例如：192.168.1.108 或对方电脑名称", "e.g., 192.168.1.108 or PC name");
            StartPairButton.Text = Loc.T("发起配对请求", "Start Pairing");
            otherCaptionLabel.Text = Loc.T("其他方式（手动密钥 / 兼容其他版本）：", "Other methods (manual key):");
            showKeyButton.Text = Loc.T("显示本机密钥", "Show Local Key");
            inputKeyButton.Text = Loc.T("输入密钥连接", "Enter Key");
            skipToMainButton.Text = Setting.Values.FirstRun
                ? Loc.T("稍后进入主界面", "Skip for Now")
                : Loc.T("关闭向导", "Close Wizard");
            UpdateTargetValidation();
            RefreshLocalInfo();
        }

        private void StatusTimerTick(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (_copyFeedbackTicks > 0)
            {
                _copyFeedbackTicks--;
            }

            RefreshLocalInfo();
        }

        private void RefreshLocalInfo()
        {
            string localName = (Common.MachineName ?? Environment.MachineName).Trim();
            localNameLabel.Text = Loc.F("电脑名称：{0}", "PC Name: {0}", localName);

            var ips = SocketStuff.GetLocalIPv4Addresses();
            if (ips.Count > 0)
            {
                _primaryIp = ips[0].ToString();
                localIpLabel.Text = Loc.F("局域网 IP：{0}", "LAN IP: {0}", string.Join(" / ", ips.Select(ip => ip.ToString())));
                SetLabelRole(localIpLabel, WizardLabelRole.Accent);
                copyIpButton.Enabled = true;
            }
            else
            {
                _primaryIp = null;
                localIpLabel.Text = Loc.T("局域网 IP：未检测到可用 IPv4", "LAN IP: No IPv4 detected");
                SetLabelRole(localIpLabel, WizardLabelRole.Warn);
                copyIpButton.Enabled = false;
            }

            copyIpButton.Text = _copyFeedbackTicks > 0 ? Loc.T("✓ 已复制", "✓ Copied") : Loc.T("复制 IP", "Copy IP");

            int port = Setting.Values.TcpPort + 1;
            if (Common.Sk != null)
            {
                listeningStatusLabel.Text = Loc.F("● 监听 {0}", "● Listening {0}", port);
                SetLabelRole(listeningStatusLabel, WizardLabelRole.Success);
            }
            else
            {
                listeningStatusLabel.Text = Loc.T("○ 启动中...", "○ Starting...");
                SetLabelRole(listeningStatusLabel, WizardLabelRole.Warn);
            }
        }

        private void TargetIpFieldTextChanged(object sender, EventArgs e)
        {
            UpdateTargetValidation();
        }

        private void TargetIpFieldKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                TryStartIpPairing();
            }
        }

        private void UpdateTargetValidation()
        {
            string raw = TargetIpField.Text ?? string.Empty;
            _lastTargetHost = raw;

            if (string.IsNullOrWhiteSpace(raw))
            {
                StartPairButton.Enabled = false;
                SetLabelRole(IpHintLabel, WizardLabelRole.Muted);
                IpHintLabel.Text = Loc.T("也可填写对方电脑名称，按回车或点击按钮发起配对", "You can also enter a PC name, then press Enter or click Start Pairing");
                return;
            }

            if (PairingManager.ValidateTargetHost(raw, out _, out string error))
            {
                StartPairButton.Enabled = true;
                SetLabelRole(IpHintLabel, WizardLabelRole.Success);
                IpHintLabel.Text = Loc.T("✓ 格式有效，点击发起配对后双方屏幕将显示 6 位验证码", "✓ Valid format. Both screens will show a 6-digit verification code");
            }
            else
            {
                StartPairButton.Enabled = false;
                SetLabelRole(IpHintLabel, WizardLabelRole.Warn);
                IpHintLabel.Text = error;
            }
        }

        private void TryStartIpPairing()
        {
            if (!PairingManager.ValidateTargetHost(TargetIpField.Text, out string targetHost, out string error))
            {
                SetLabelRole(IpHintLabel, WizardLabelRole.Warn);
                IpHintLabel.Text = error;
                _ = TargetIpField.Focus();
                return;
            }

            _lastTargetHost = targetHost;
            SendNextPage(new SetupPageIpPairing(targetHost));
        }

        private void StartPairButtonClick(object sender, EventArgs e)
        {
            TryStartIpPairing();
        }

        private void CopyIpButtonClick(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_primaryIp))
            {
                return;
            }

            try
            {
                System.Windows.Forms.Clipboard.SetText(_primaryIp);
                _copyFeedbackTicks = 2;
                copyIpButton.Text = Loc.T("✓ 已复制", "✓ Copied");
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        private void ShowKeyButtonClick(object sender, EventArgs e)
        {
            SendNextPage(new SetupPage2b());
        }

        private void InputKeyButtonClick(object sender, EventArgs e)
        {
            SendNextPage(new SetupPage2aa());
        }

        private void SkipToMainButtonClick(object sender, EventArgs e)
        {
            bool wasFirstRun = Setting.Values.FirstRun;
            Setting.Values.FirstRun = false;
            MachineStuff.CloseSetupForm();
            if (!wasFirstRun && Common.MatrixForm != null && !Common.MatrixForm.IsDisposed)
            {
                Common.MatrixForm.WindowState = FormWindowState.Normal;
                Common.MatrixForm.BringToFront();
                Common.MatrixForm.Activate();
            }
            else
            {
                MachineStuff.ShowMachineMatrix();
            }
        }
    }
}
