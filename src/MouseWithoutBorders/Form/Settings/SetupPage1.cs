// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;

namespace MouseWithoutBorders
{
    public partial class SetupPage1 : SettingsFormPage
    {
        private static string _lastTargetHost = string.Empty;
        private readonly Timer _statusTimer;
        private string _primaryIp;

        public SetupPage1()
            : this(restorePreviousTarget: false)
        {
        }

        public SetupPage1(bool restorePreviousTarget)
        {
            InitializeComponent();

            if (!Setting.Values.FirstRun)
            {
                skipToMainButton.Text = "关闭向导";
            }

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

        private void StatusTimerTick(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            RefreshLocalInfo();
        }

        private void RefreshLocalInfo()
        {
            string localName = (Common.MachineName ?? Environment.MachineName).Trim();
            localNameLabel.Text = $"电脑名称：{localName}";

            var ips = SocketStuff.GetLocalIPv4Addresses();
            if (ips.Count > 0)
            {
                _primaryIp = ips[0].ToString();
                localIpLabel.Text = $"局域网 IP：{string.Join(" / ", ips.Select(ip => ip.ToString()))}";
                copyIpButton.Enabled = true;
            }
            else
            {
                _primaryIp = null;
                localIpLabel.Text = "局域网 IP：未检测到可用 IPv4";
                copyIpButton.Enabled = false;
            }

            int port = Setting.Values.TcpPort + 1;
            if (Common.Sk != null)
            {
                listeningStatusLabel.ForeColor = Color.FromArgb(215, 255, 215);
                listeningStatusLabel.Text = $"● 正在监听端口 {port}，可随时接收对方配对请求";
            }
            else
            {
                listeningStatusLabel.ForeColor = Color.FromArgb(255, 244, 150);
                listeningStatusLabel.Text = $"○ 正在启动监听端口 {port}...";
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
                IpHintLabel.ForeColor = Color.FromArgb(225, 242, 255);
                IpHintLabel.Text = "也可填写对方电脑名称，按回车或点击按钮发起配对";
                return;
            }

            if (PairingManager.ValidateTargetHost(raw, out _, out string error))
            {
                StartPairButton.Enabled = true;
                IpHintLabel.ForeColor = Color.FromArgb(215, 255, 215);
                IpHintLabel.Text = "✓ 格式有效，点击发起配对后双方屏幕将显示 6 位验证码";
            }
            else
            {
                StartPairButton.Enabled = false;
                IpHintLabel.ForeColor = Color.FromArgb(255, 244, 150);
                IpHintLabel.Text = error;
            }
        }

        private void TryStartIpPairing()
        {
            if (!PairingManager.ValidateTargetHost(TargetIpField.Text, out string targetHost, out string error))
            {
                IpHintLabel.ForeColor = Color.FromArgb(255, 244, 150);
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
                listeningStatusLabel.ForeColor = Color.FromArgb(215, 255, 215);
                listeningStatusLabel.Text = $"✓ 已复制本机 IP（{_primaryIp}）到剪贴板";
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
