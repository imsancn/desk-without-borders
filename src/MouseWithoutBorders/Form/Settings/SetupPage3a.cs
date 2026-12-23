// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Properties;

namespace MouseWithoutBorders
{
    public partial class SetupPage3a : SettingsFormPage
    {
        private readonly Image[] _frames = { Images.copy_paste_example, Images.drag_example, Images.keyboard_example };
        private readonly string[] _messages =
        {
            "跨屏幕复制与粘贴",
            "跨屏幕拖拽传输文件",
            "跨屏幕共享键盘",
        };

        private readonly int[] _timing = { 1000, 1000, 2000 };
        private readonly Timer _animationTimer;
        private readonly Timer _pollTimer;
        private readonly string _targetHost;

        private int _animationFrame;
        private int _pollTicks;
        private bool _transitioned;
        private bool _startedConnect;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool ReturnToSettings { get; set; }

        public SetupPage3a()
            : this(null)
        {
        }

        public SetupPage3a(string targetHost)
        {
            _targetHost = targetHost?.Trim();
            InitializeComponent();
            BackButtonVisible = true;

            if (!string.IsNullOrEmpty(_targetHost))
            {
                TargetLabel.Text = $"目标服务端：{_targetHost}";
            }
            else
            {
                TargetLabel.Text = "正在与服务端建立加密连接";
            }

            _animationTimer = new Timer { Interval = 1000 };
            _animationTimer.Tick += AnimationTimerTick;

            _pollTimer = new Timer { Interval = 250 };
            _pollTimer.Tick += PollTimerTick;
        }

        protected override SettingsFormPage CreateBackPage()
        {
            return new SetupPage2ab("已取消连接，请确认服务端信息后重试。");
        }

        private void ShowStatus(string status)
        {
            labelStatus.Text = status;
            Logger.Log(status);
        }

        public override void OnPageClosing()
        {
            _animationTimer?.Stop();
            _animationTimer?.Dispose();
            _pollTimer?.Stop();
            _pollTimer?.Dispose();
            base.OnPageClosing();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            UpdateAnimation();
            _animationTimer.Start();

            ShowStatus($"正在连接服务端{(_targetHost != null ? $"「{_targetHost}」" : string.Empty)}...");

            // Let the UI paint before reopening sockets.
            BeginInvoke(new MethodInvoker(StartConnectionAttempt));
        }

        private void StartConnectionAttempt()
        {
            if (_transitioned || IsDisposed || _startedConnect)
            {
                return;
            }

            _startedConnect = true;
            Common.GetMachineName();
            SocketStuff.ResetClientDiagnostics();
            MachineStuff.SwitchToMultipleMode(false, false);
            Common.ReopenSockets(true);
            _pollTicks = 0;
            _pollTimer.Start();
        }

        private void PollTimerTick(object sender, EventArgs e)
        {
            if (_transitioned || IsDisposed)
            {
                return;
            }

            var connectedSocket = Common.GetConnectedClientSocket() ?? Common.GetAnyConnectedSocket();
            if (connectedSocket != null)
            {
                _transitioned = true;
                _pollTimer.Stop();
                _animationTimer.Stop();

                ShowStatus($"已连接：{connectedSocket.MachineName}");
                InitAndCleanup.UpdateMachineTimeAndID();
                Setting.Values.FirstRun = false;

                SendNextPage(new SetupPage4(isServer: false, peerName: connectedSocket.MachineName));
                return;
            }

            if (SocketStuff.LastClientProtocolMismatch)
            {
                FinishWithError("协议版本不兼容！请确认服务端与客户端均为同一独立版无界鼠标（不支持连接旧版 Microsoft Garage 2.2）。");
                return;
            }

            if (SocketStuff.InvalidKeyFoundOnClientSocket || SocketStuff.InvalidKeyFound)
            {
                FinishWithError("安全密钥不匹配！请核对服务端与客户端的密钥是否完全一致（区分大小写），并确认版本一致。");
                return;
            }

            _pollTicks++;
            int elapsedSec = _pollTicks / 4;
            if (_pollTicks % 4 == 0 && elapsedSec < 12)
            {
                labelStatus.Text = $"正在连接服务端{(_targetHost != null ? $"「{_targetHost}」" : string.Empty)}...（{elapsedSec}s / 12s）";
            }

            if (_pollTicks >= 48)
            {
                if (!string.IsNullOrEmpty(SocketStuff.LastClientDnsErrorMachine))
                {
                    FinishWithError($"无法解析服务端名称「{_targetHost}」。建议改填服务端向导中显示的局域网 IP 地址重试。");
                }
                else
                {
                    FinishWithError($"连接服务端「{_targetHost}」超时。请确认服务端已运行、两台电脑处于同一局域网，且防火墙已放行端口 15100-15101。");
                }
            }
        }

        private void FinishWithError(string message)
        {
            if (_transitioned)
            {
                return;
            }

            _transitioned = true;
            _pollTimer.Stop();
            _animationTimer.Stop();
            Logger.Log(message);
            SendNextPage(new SetupPage2ab(message));
        }

        private void AnimationTimerTick(object sender, EventArgs e)
        {
            if (_transitioned || IsDisposed)
            {
                return;
            }

            UpdateAnimation();
        }

        private void UpdateAnimation()
        {
            ExamplePicture.Image = _frames[_animationFrame];
            MessageLabel.Text = _messages[_animationFrame];
            _animationTimer.Interval = _timing[_animationFrame];
            _animationFrame = (_animationFrame + 1) % _frames.Length;
        }
    }
}
