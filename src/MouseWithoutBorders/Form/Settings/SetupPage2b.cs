// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    public partial class SetupPage2b : SettingsFormPage
    {
        private readonly Timer _statusTimer;
        private readonly HashSet<string> _initialConnectedPeers;
        private int _initialAuthFailureCount;
        private int _dotCount;
        private int _feedbackTicks;
        private string _feedbackMessage;
        private WizardBannerKind _feedbackKind;
        private bool _transitioned;

        internal override int WizardStepIndex => 2;

        public SetupPage2b()
        {
            InitializeComponent();
            BackButtonVisible = true;

            ApplyLanguage();
            EnsureServerKeyReady();
            RefreshServerInfo();

            _initialConnectedPeers = Common.GetConnectedPeerNames();
            _initialAuthFailureCount = SocketStuff.ServerAuthFailureCount;
            SocketStuff.ResetClientDiagnostics();

            _statusTimer = new Timer { Interval = 500 };
            _statusTimer.Tick += StatusTimerTick;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Common.ReopenSockets(true);
            _statusTimer.Start();
            UpdateStatusText();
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
            UpdateStatusText();
        }

        internal override void ApplyLanguage()
        {
            base.ApplyLanguage();
            titleLabel.Text = Loc.T("显示本机密钥", "Show Local Key");
            subtitleLabel.Text = Loc.T("在另一台电脑选择「输入密钥连接」并填写以下信息", "On the other PC, choose \"Enter Key\" and fill in the details below");
            keyCaptionLabel.Text = Loc.T("安全密钥（区分大小写）", "Security Key (case-sensitive)");
            CopyKeyButton.Text = Loc.T("复制", "Copy");
            RegenerateKeyButton.Text = Loc.T("重新生成", "Regenerate");
            nameCaptionLabel.Text = Loc.T("本机电脑名称", "This PC Name");
            CopyNameButton.Text = Loc.T("复制", "Copy");
            ipCaptionLabel.Text = Loc.T("局域网 IPv4 地址（名称无法解析时使用）", "LAN IPv4 Address (fallback if hostname fails)");
            CopyIpButton.Text = Loc.T("复制", "Copy");
            EnterSettingsButton.Text = Setting.Values.FirstRun
                ? Loc.T("稍后配对，进入主界面", "Skip & Open Settings")
                : Loc.T("关闭向导", "Close Wizard");
            RefreshServerInfo();
            UpdateStatusText();
        }

        protected override SettingsFormPage CreateBackPage()
        {
            return new SetupPage1();
        }

        internal void NotifyPeerConnected(string peerName)
        {
            if (_transitioned)
            {
                return;
            }

            _transitioned = true;
            _statusTimer?.Stop();
            Setting.Values.FirstRun = false;
            SendNextPage(new SetupPage4(isServer: true, peerName: peerName));
        }

        private static void EnsureServerKeyReady()
        {
            if (string.IsNullOrWhiteSpace(Encryption.MyKey) || !Encryption.IsKeyValid(Encryption.MyKey, out _))
            {
                var key = Encryption.CreateRandomKey();
                Setting.Values.PauseInstantSaving = true;
                try
                {
                    Setting.Values.MyKey = key;
                    Encryption.MyKey = key;
                    Encryption.MagicNumber = Encryption.Get24BitHash(key);
                    Encryption.GeneratedKey = true;
                }
                finally
                {
                    Setting.Values.PauseInstantSaving = false;
                }

                Setting.Values.SaveSettings();
            }
            else
            {
                Encryption.MagicNumber = Encryption.Get24BitHash(Encryption.MyKey);
                Encryption.GeneratedKey = true;
            }
        }

        private void RefreshServerInfo()
        {
            SecurityCodeTextBox.Text = GetSecureKey();
            MachineNameTextBox.Text = Common.MachineName?.Trim() ?? Environment.MachineName;

            var ips = SocketStuff.GetLocalIPv4Addresses();
            if (ips.Count > 0)
            {
                LocalIpTextBox.Text = string.Join(" / ", ips.Select(ip => ip.ToString()));
                CopyIpButton.Enabled = true;
                CopyIpButton.Tag = ips[0].ToString();
            }
            else
            {
                LocalIpTextBox.Text = Loc.T("未检测到可用局域网 IPv4", "No LAN IPv4 detected");
                CopyIpButton.Enabled = false;
                CopyIpButton.Tag = null;
            }
        }

        private void StatusTimerTick(object sender, EventArgs e)
        {
            if (_transitioned || IsDisposed)
            {
                return;
            }

            var connected = Common.Sk != null ? FindNewlyConnectedPeer() : null;
            if (connected != null)
            {
                NotifyPeerConnected(connected.MachineName);
                return;
            }

            if (_feedbackTicks > 0)
            {
                _feedbackTicks--;
            }

            _dotCount = (_dotCount + 1) % 4;
            UpdateStatusText();
        }

        private TcpSk FindNewlyConnectedPeer()
        {
            var sk = Common.Sk;
            if (sk == null)
            {
                return null;
            }

            lock (sk.TcpSocketsLock)
            {
                return sk.TcpSockets?.FirstOrDefault(item =>
                    item.Status == SocketStatus.Connected &&
                    !string.IsNullOrWhiteSpace(item.MachineName) &&
                    !_initialConnectedPeers.Contains(item.MachineName.Trim()));
            }
        }

        private void ShowFeedback(string message, WizardBannerKind kind)
        {
            _feedbackMessage = message;
            _feedbackKind = kind;
            _feedbackTicks = 5;
            StatusLabel.Text = message;
            SetBanner(StatusCard, StatusLabel, kind);
        }

        private void UpdateStatusText()
        {
            if (SocketStuff.ServerAuthFailureCount > _initialAuthFailureCount)
            {
                StatusLabel.Text = Loc.T(
                    "检测到客户端尝试连接，但安全密钥不匹配！\r\n请核对客户端输入的密钥是否完全一致（区分大小写）。",
                    "A client tried to connect, but the security key does not match!\r\nVerify the key entered on the client (case-sensitive).");
                SetBanner(StatusCard, StatusLabel, WizardBannerKind.Warn);
                return;
            }

            if (_feedbackTicks > 0 && !string.IsNullOrEmpty(_feedbackMessage))
            {
                StatusLabel.Text = _feedbackMessage;
                SetBanner(StatusCard, StatusLabel, _feedbackKind);
                return;
            }

            int port = Setting.Values.TcpPort;
            StatusLabel.Text = Loc.F(
                "正在监听端口 {0} / {1}，等待客户端连接{2}",
                "Listening on ports {0} / {1}, waiting for client{2}",
                port,
                port + 1,
                new string('.', _dotCount));
            SetBanner(StatusCard, StatusLabel, WizardBannerKind.Info);
        }

        private void CopyToClipboard(string text, string label)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            try
            {
                System.Windows.Forms.Clipboard.SetText(text);
                ShowFeedback(Loc.F("✓ 已复制{0}到剪贴板。", "✓ Copied {0} to clipboard.", label), WizardBannerKind.Success);
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        private void CopyKeyButtonClick(object sender, EventArgs e)
        {
            CopyToClipboard(SecurityCodeTextBox.Text, Loc.T("安全密钥", "security key"));
        }

        private void RegenerateKeyButtonClick(object sender, EventArgs e)
        {
            var key = Encryption.CreateRandomKey();
            Setting.Values.PauseInstantSaving = true;
            try
            {
                Setting.Values.MyKey = key;
                Encryption.MyKey = key;
                Encryption.MagicNumber = Encryption.Get24BitHash(key);
                Encryption.GeneratedKey = true;
            }
            finally
            {
                Setting.Values.PauseInstantSaving = false;
            }

            Setting.Values.SaveSettings();
            _initialAuthFailureCount = SocketStuff.ServerAuthFailureCount;
            SocketStuff.ResetClientDiagnostics();
            RefreshServerInfo();
            Common.ReopenSockets(true);

            ShowFeedback(Loc.T("✓ 已生成新的安全密钥，请同步填入客户端。", "✓ New key generated. Update the client with the new key."), WizardBannerKind.Success);
        }

        private void CopyNameButtonClick(object sender, EventArgs e)
        {
            CopyToClipboard(MachineNameTextBox.Text, Loc.T("服务端电脑名称", "PC name"));
        }

        private void CopyIpButtonClick(object sender, EventArgs e)
        {
            CopyToClipboard(CopyIpButton.Tag as string ?? LocalIpTextBox.Text, Loc.T("局域网 IP", "LAN IP"));
        }

        private void EnterSettingsButtonClick(object sender, EventArgs e)
        {
            _transitioned = true;
            _statusTimer?.Stop();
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
