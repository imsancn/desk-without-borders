// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;

namespace MouseWithoutBorders
{
    public sealed class SetupPageIpPairing : SettingsFormPage
    {
        private const int ConfirmCountdownSeconds = 60;
        private readonly string _targetHost;
        private readonly Label _titleLabel;
        private readonly Label _targetLabel;
        private readonly Label _codeCaptionLabel;
        private readonly Label _codeLabel;
        private readonly Label _countdownLabel;
        private readonly Label _statusLabel;
        private readonly ImageButton _actionButton;
        private readonly System.Windows.Forms.Timer _countdownTimer;
        private readonly System.Windows.Forms.Timer _connectPollTimer;

        private CancellationTokenSource _pairingCts;
        private int _secondsRemaining;
        private int _connectPollTicks;
        private string _pairedPeerName;
        private bool _isRunning;
        private bool _transitioned;

        public SetupPageIpPairing(string targetHost)
        {
            _targetHost = (targetHost ?? string.Empty).Trim();

            SuspendLayout();
            BackColor = Color.DodgerBlue;
            DoubleBuffered = true;
            Name = "SetupPageIpPairing";
            Size = new Size(453, 438);
            BackButtonVisible = true;

            _titleLabel = new Label
            {
                Font = new Font("Microsoft YaHei UI", 19F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(68, 16),
                Size = new Size(317, 40),
                Text = "正在发起配对",
                TextAlign = ContentAlignment.MiddleCenter,
            };

            _targetLabel = new Label
            {
                Font = new Font("Microsoft YaHei UI", 9.75F),
                ForeColor = Color.FromArgb(225, 242, 255),
                Location = new Point(30, 58),
                Size = new Size(393, 24),
                Text = $"目标电脑：{_targetHost}",
                TextAlign = ContentAlignment.MiddleCenter,
            };

            var divider = new Panel
            {
                BackColor = Color.White,
                Location = new Point(30, 90),
                Size = new Size(393, 1),
            };

            var codePanel = new Panel
            {
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(36, 114),
                Size = new Size(381, 134),
            };

            _codeCaptionLabel = new Label
            {
                Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(75, 96, 124),
                Location = new Point(12, 14),
                Size = new Size(355, 22),
                Text = "正在建立安全握手...",
                TextAlign = ContentAlignment.MiddleCenter,
            };

            _codeLabel = new Label
            {
                Font = new Font("Consolas", 26F, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 103, 192),
                Location = new Point(12, 42),
                Size = new Size(355, 52),
                Text = "··· ···",
                TextAlign = ContentAlignment.MiddleCenter,
            };

            _countdownLabel = new Label
            {
                Font = new Font("Microsoft YaHei UI", 8.75F),
                ForeColor = Color.FromArgb(100, 118, 140),
                Location = new Point(12, 98),
                Size = new Size(355, 22),
                Text = string.Empty,
                TextAlign = ContentAlignment.MiddleCenter,
            };

            codePanel.Controls.Add(_codeCaptionLabel);
            codePanel.Controls.Add(_codeLabel);
            codePanel.Controls.Add(_countdownLabel);

            _statusLabel = new Label
            {
                Font = new Font("Microsoft YaHei UI", 9.25F),
                ForeColor = Color.White,
                Location = new Point(30, 266),
                Size = new Size(393, 74),
                Text = $"正在连接「{_targetHost}」...",
                TextAlign = ContentAlignment.MiddleCenter,
            };

            _actionButton = new ImageButton
            {
                Cursor = Cursors.Hand,
                Location = new Point(116, 358),
                Size = new Size(220, 44),
                OverlayBackColor = Color.FromArgb(0, 90, 158),
                OverlayText = "取消配对",
                TabStop = false,
            };
            _actionButton.Click += ActionButtonClick;

            Controls.Add(_actionButton);
            Controls.Add(_statusLabel);
            Controls.Add(codePanel);
            Controls.Add(divider);
            Controls.Add(_targetLabel);
            Controls.Add(_titleLabel);

            Controls.SetChildIndex(_titleLabel, 0);
            Controls.SetChildIndex(_targetLabel, 0);
            Controls.SetChildIndex(divider, 0);
            Controls.SetChildIndex(codePanel, 0);
            Controls.SetChildIndex(_statusLabel, 0);
            Controls.SetChildIndex(_actionButton, 0);

            _countdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _countdownTimer.Tick += CountdownTimerTick;

            _connectPollTimer = new System.Windows.Forms.Timer { Interval = 250 };
            _connectPollTimer.Tick += ConnectPollTimerTick;

            ResumeLayout(false);
        }

        protected override SettingsFormPage CreateBackPage()
        {
            CancelPairing();
            return new SetupPage1(restorePreviousTarget: true);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            BeginInvoke(new MethodInvoker(StartPairingAttempt));
        }

        public override void OnPageClosing()
        {
            CancelPairing();
            _countdownTimer?.Stop();
            _countdownTimer?.Dispose();
            _connectPollTimer?.Stop();
            _connectPollTimer?.Dispose();
            base.OnPageClosing();
        }

        private void CancelPairing()
        {
            var cts = Interlocked.Exchange(ref _pairingCts, null);
            if (cts != null)
            {
                try
                {
                    cts.Cancel();
                }
                catch
                {
                    // Ignored.
                }

                cts.Dispose();
            }
        }

        private void ActionButtonClick(object sender, EventArgs e)
        {
            if (_isRunning)
            {
                CancelPairing();
                SendNextPage(new SetupPage1(restorePreviousTarget: true));
            }
            else
            {
                StartPairingAttempt();
            }
        }

        private void StartPairingAttempt()
        {
            if (_transitioned || IsDisposed)
            {
                return;
            }

            CancelPairing();
            _countdownTimer.Stop();
            _connectPollTimer.Stop();

            _pairingCts = new CancellationTokenSource();
            var token = _pairingCts.Token;
            _isRunning = true;

            _titleLabel.Text = "正在发起配对";
            _codeCaptionLabel.Text = "正在建立安全握手...";
            _codeLabel.ForeColor = Color.FromArgb(0, 103, 192);
            _codeLabel.Text = "··· ···";
            _countdownLabel.Text = string.Empty;
            _statusLabel.ForeColor = Color.White;
            _statusLabel.Text = $"正在连接「{_targetHost}」...";
            _actionButton.OverlayBackColor = Color.FromArgb(0, 90, 158);
            _actionButton.OverlayText = "取消配对";

            _ = Task.Run(async () =>
            {
                var result = await PairingManager.StartOutgoingPairingAsync(
                    _targetHost,
                    status => RunOnUi(() =>
                    {
                        if (!_transitioned && _isRunning)
                        {
                            _statusLabel.ForeColor = Color.White;
                            _statusLabel.Text = status;
                        }
                    }),
                    challenge => RunOnUi(() => OnChallengeReady(challenge)),
                    token).ConfigureAwait(false);

                RunOnUi(() => OnPairingFinished(result));
            });
        }

        private void OnChallengeReady(PairingChallengeInfo challenge)
        {
            if (_transitioned || IsDisposed)
            {
                return;
            }

            _titleLabel.Text = "等待对方确认";
            _targetLabel.Text = $"对方电脑：{challenge.PeerMachineName}（{challenge.PeerIp}）";
            _codeCaptionLabel.Text = "配对验证码（请确认对方屏幕显示相同数字）";
            _codeLabel.ForeColor = Color.FromArgb(0, 103, 192);
            _codeLabel.Text = challenge.VerificationCode;
            _secondsRemaining = ConfirmCountdownSeconds;
            _countdownLabel.Text = $"等待对方点击「同意配对」（剩余 {_secondsRemaining}s）";
            _statusLabel.ForeColor = Color.White;
            _statusLabel.Text = $"请在对方电脑「{challenge.PeerMachineName}」上核对验证码并点击「同意配对」。";
            _countdownTimer.Start();
        }

        private void CountdownTimerTick(object sender, EventArgs e)
        {
            if (_transitioned || IsDisposed)
            {
                _countdownTimer.Stop();
                return;
            }

            _secondsRemaining--;
            if (_secondsRemaining > 0)
            {
                _countdownLabel.Text = $"等待对方点击「同意配对」（剩余 {_secondsRemaining}s）";
            }
            else
            {
                _countdownLabel.Text = "等待超时...";
                _countdownTimer.Stop();
            }
        }

        private void OnPairingFinished(PairingResult result)
        {
            if (_transitioned || IsDisposed)
            {
                return;
            }

            _countdownTimer.Stop();
            if (result.Outcome == PairingOutcome.Success)
            {
                _pairedPeerName = result.PeerMachineName;
                _titleLabel.Text = "对方已确认";
                _codeCaptionLabel.Text = "安全密钥同步完成";
                _codeLabel.ForeColor = Color.FromArgb(16, 137, 62);
                _codeLabel.Text = "✓";
                _countdownLabel.Text = string.Empty;
                _statusLabel.ForeColor = Color.FromArgb(215, 255, 215);
                _statusLabel.Text = $"对方已确认，正在与「{_pairedPeerName}」建立加密连接...";
                _actionButton.Enabled = false;

                if (Common.MatrixForm != null && !Common.MatrixForm.IsDisposed)
                {
                    Common.MatrixForm.RefreshFromSettings();
                }

                _connectPollTicks = 0;
                _ = Task.Run(async () =>
                {
                    await Task.Delay(250).ConfigureAwait(false);
                    try
                    {
                        InitAndCleanup.ReopenSocketDueToReadError = true;
                        Common.ReopenSockets(true);
                    }
                    catch (Exception ex)
                    {
                        Logger.Log(ex);
                    }

                    RunOnUi(() =>
                    {
                        if (!_transitioned && !IsDisposed)
                        {
                            _connectPollTimer.Start();
                        }
                    });
                });
                return;
            }

            _isRunning = false;
            _actionButton.Enabled = true;

            if (result.Outcome == PairingOutcome.Canceled)
            {
                SendNextPage(new SetupPage1(restorePreviousTarget: true));
                return;
            }

            _titleLabel.Text = "配对未完成";
            _codeCaptionLabel.Text = "配对失败";
            _codeLabel.ForeColor = Color.FromArgb(196, 43, 28);
            _codeLabel.Text = "✕";
            _countdownLabel.Text = string.Empty;
            _statusLabel.ForeColor = Color.FromArgb(255, 244, 150);
            _statusLabel.Text = string.IsNullOrWhiteSpace(result.ErrorMessage)
                ? "配对失败，请确认两台电脑均已运行 DWB 后重试。"
                : result.ErrorMessage;
            _actionButton.OverlayBackColor = Color.FromArgb(16, 137, 62);
            _actionButton.OverlayText = "重新发起配对";
        }

        private void ConnectPollTimerTick(object sender, EventArgs e)
        {
            if (_transitioned || IsDisposed)
            {
                _connectPollTimer.Stop();
                return;
            }

            var connected = !string.IsNullOrWhiteSpace(_pairedPeerName)
                ? Common.GetConnectedSocketByName(_pairedPeerName)
                : Common.GetAnyConnectedSocket();
            if (connected != null)
            {
                _transitioned = true;
                _connectPollTimer.Stop();
                SendNextPage(new SetupPage4(isServer: false, peerName: connected.MachineName, isIpPairing: true));
                return;
            }

            _connectPollTicks++;
            if (_connectPollTicks >= 40)
            {
                _transitioned = true;
                _connectPollTimer.Stop();
                SendNextPage(new SetupPage4(isServer: false, peerName: _pairedPeerName, isIpPairing: true));
            }
        }

        private void RunOnUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            try
            {
                BeginInvoke(new MethodInvoker(action));
            }
            catch
            {
                // Control closing.
            }
        }
    }
}
