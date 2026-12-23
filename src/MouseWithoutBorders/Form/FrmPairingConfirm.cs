// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using MouseWithoutBorders.Core;

namespace MouseWithoutBorders
{
    internal sealed class FrmPairingConfirm : System.Windows.Forms.Form
    {
        private const int TimeoutSeconds = 60;
        private readonly TaskCompletionSource<PairingUserDecision> _tcs;
        private readonly System.Windows.Forms.Timer _countdownTimer;
        private readonly Button _acceptButton;
        private readonly Button _rejectButton;
        private readonly CancellationTokenRegistration _cancelRegistration;
        private int _secondsRemaining = TimeoutSeconds;
        private int _completed;

        private FrmPairingConfirm(
            PairingChallengeInfo challenge,
            TaskCompletionSource<PairingUserDecision> tcs,
            CancellationToken remoteCancelToken)
        {
            _tcs = tcs;

            Text = "DWB - 配对确认";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ShowInTaskbar = true;
            BackColor = Color.FromArgb(245, 247, 250);
            ClientSize = new Size(428, 322);
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Microsoft YaHei UI", 9.5F);

            // Header bar
            var headerPanel = new Panel
            {
                BackColor = Color.FromArgb(0, 103, 192),
                Dock = DockStyle.Top,
                Height = 58,
            };

            var titleLabel = new Label
            {
                ForeColor = Color.White,
                Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold),
                Text = "收到电脑配对请求",
                Location = new Point(20, 12),
                Size = new Size(388, 34),
                TextAlign = ContentAlignment.MiddleLeft,
            };
            headerPanel.Controls.Add(titleLabel);

            // Peer info
            var peerNameLabel = new Label
            {
                Text = $"对方电脑：{challenge.PeerMachineName}",
                Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(24, 48, 84),
                Location = new Point(24, 74),
                Size = new Size(380, 24),
            };

            var peerIpLabel = new Label
            {
                Text = $"对方 IP 地址：{(challenge.PeerIp != null ? challenge.PeerIp.ToString() : "未知")}",
                Font = new Font("Consolas", 10F),
                ForeColor = Color.FromArgb(80, 96, 118),
                Location = new Point(24, 100),
                Size = new Size(380, 22),
            };

            // Verification code card
            var codePanel = new Panel
            {
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(24, 130),
                Size = new Size(380, 86),
            };

            var codeCaption = new Label
            {
                Text = "配对验证码（请与对方屏幕显示的数字核对一致）",
                Font = new Font("Microsoft YaHei UI", 8.75F),
                ForeColor = Color.FromArgb(90, 106, 128),
                Location = new Point(10, 10),
                Size = new Size(358, 20),
                TextAlign = ContentAlignment.MiddleCenter,
            };

            var codeLabel = new Label
            {
                Text = challenge.VerificationCode,
                Font = new Font("Consolas", 25F, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 103, 192),
                Location = new Point(10, 32),
                Size = new Size(358, 44),
                TextAlign = ContentAlignment.MiddleCenter,
            };
            codePanel.Controls.Add(codeCaption);
            codePanel.Controls.Add(codeLabel);

            // Context note
            var noteLabel = new Label
            {
                Text = challenge.WillAdoptPeerKey
                    ? "同意后将自动同步对方的加密密钥并建立连接。"
                    : "同意后将自动把本机加密密钥安全同步给对方并建立连接。",
                Font = new Font("Microsoft YaHei UI", 8.75F),
                ForeColor = Color.FromArgb(75, 90, 110),
                Location = new Point(24, 226),
                Size = new Size(380, 32),
                TextAlign = ContentAlignment.MiddleCenter,
            };

            // Action buttons
            _acceptButton = new Button
            {
                BackColor = Color.FromArgb(16, 137, 62),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 9.75F, FontStyle.Bold),
                Text = $"同意配对 ({_secondsRemaining}s)",
                Location = new Point(56, 266),
                Size = new Size(156, 38),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
            };
            _acceptButton.FlatAppearance.BorderSize = 0;
            _acceptButton.Click += (_, _) => Finish(PairingUserDecision.Accept);

            _rejectButton = new Button
            {
                BackColor = Color.FromArgb(228, 232, 238),
                ForeColor = Color.FromArgb(40, 50, 65),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 9.75F),
                Text = "拒绝",
                Location = new Point(228, 266),
                Size = new Size(144, 38),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
            };
            _rejectButton.FlatAppearance.BorderSize = 0;
            _rejectButton.Click += (_, _) => Finish(PairingUserDecision.Reject);

            AcceptButton = _acceptButton;
            CancelButton = _rejectButton;

            Controls.Add(headerPanel);
            Controls.Add(peerNameLabel);
            Controls.Add(peerIpLabel);
            Controls.Add(codePanel);
            Controls.Add(noteLabel);
            Controls.Add(_acceptButton);
            Controls.Add(_rejectButton);

            _countdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _countdownTimer.Tick += (_, _) =>
            {
                _secondsRemaining--;
                if (_secondsRemaining <= 0)
                {
                    Finish(PairingUserDecision.Timeout);
                }
                else
                {
                    _acceptButton.Text = $"同意配对 ({_secondsRemaining}s)";
                }
            };

            _cancelRegistration = remoteCancelToken.Register(() =>
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke(new MethodInvoker(() => Finish(PairingUserDecision.RemoteCanceled)));
                    }
                    catch
                    {
                        _tcs.TrySetResult(PairingUserDecision.RemoteCanceled);
                    }
                }
                else
                {
                    _tcs.TrySetResult(PairingUserDecision.RemoteCanceled);
                }
            });
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _countdownTimer.Start();
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _countdownTimer?.Stop();
            if (Volatile.Read(ref _completed) == 0)
            {
                _ = Interlocked.Exchange(ref _completed, 1);
                _tcs.TrySetResult(PairingUserDecision.Reject);
            }

            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _cancelRegistration.Dispose();
                _countdownTimer?.Dispose();
            }

            base.Dispose(disposing);
        }

        private void Finish(PairingUserDecision decision)
        {
            if (Interlocked.Exchange(ref _completed, 1) != 0)
            {
                return;
            }

            _countdownTimer?.Stop();
            _tcs.TrySetResult(decision);
            if (!IsDisposed)
            {
                Close();
            }
        }

        internal static Task<PairingUserDecision> ShowAsync(PairingChallengeInfo challenge, CancellationToken remoteCancelToken)
        {
            var tcs = new TaskCompletionSource<PairingUserDecision>(TaskCreationOptions.RunContinuationsAsynchronously);

            Common.DoSomethingInUIThread(
                () =>
                {
                    if (remoteCancelToken.IsCancellationRequested)
                    {
                        tcs.TrySetResult(PairingUserDecision.RemoteCanceled);
                        return;
                    }

                    var form = new FrmPairingConfirm(challenge, tcs, remoteCancelToken);
                    form.Show();
                    form.BringToFront();
                    form.Activate();
                },
                blocking: false);

            return tcs.Task;
        }
    }
}
