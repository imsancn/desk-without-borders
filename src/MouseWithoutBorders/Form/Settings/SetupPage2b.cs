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

namespace MouseWithoutBorders
{
    public partial class SetupPage2b : SettingsFormPage
    {
        private readonly Timer _statusTimer;
        private readonly HashSet<string> _initialConnectedPeers;
        private int _initialAuthFailureCount;
        private int _dotCount;
        private bool _transitioned;

        public SetupPage2b()
        {
            InitializeComponent();
            BackButtonVisible = true;

            if (!Setting.Values.FirstRun)
            {
                EnterSettingsButton.OverlayText = "关闭向导";
            }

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
                LocalIpTextBox.Text = "未检测到可用局域网 IPv4";
                CopyIpButton.Enabled = false;
                CopyIpButton.Tag = null;
            }
        }

        private void StatusTimerTick(object sender, EventArgs e)
        {
            if (_transitioned)
            {
                return;
            }

            var connected = Common.Sk != null ? FindNewlyConnectedPeer() : null;
            if (connected != null)
            {
                NotifyPeerConnected(connected.MachineName);
                return;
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

        private void UpdateStatusText()
        {
            if (SocketStuff.ServerAuthFailureCount > _initialAuthFailureCount)
            {
                StatusLabel.ForeColor = Color.FromArgb(255, 244, 150);
                StatusLabel.Text = "检测到客户端尝试连接，但安全密钥不匹配！\r\n请核对客户端输入的密钥是否完全一致（区分大小写）。";
            }
            else
            {
                StatusLabel.ForeColor = Color.White;
                int port = Setting.Values.TcpPort;
                StatusLabel.Text = $"正在监听端口 {port} / {port + 1}，等待客户端连接{new string('.', _dotCount)}";
            }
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
                StatusLabel.ForeColor = Color.FromArgb(215, 255, 215);
                StatusLabel.Text = $"已复制{label}到剪贴板。";
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        private void CopyKeyButtonClick(object sender, EventArgs e)
        {
            CopyToClipboard(SecurityCodeTextBox.Text, "安全密钥");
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

            StatusLabel.ForeColor = Color.FromArgb(215, 255, 215);
            StatusLabel.Text = "已生成新的安全密钥，请同步填入客户端。";
        }

        private void CopyNameButtonClick(object sender, EventArgs e)
        {
            CopyToClipboard(MachineNameTextBox.Text, "服务端电脑名称");
        }

        private void CopyIpButtonClick(object sender, EventArgs e)
        {
            CopyToClipboard(CopyIpButton.Tag as string ?? LocalIpTextBox.Text, "局域网 IP");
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
