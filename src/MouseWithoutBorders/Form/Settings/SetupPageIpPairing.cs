// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    public sealed class SetupPageIpPairing : SettingsFormPage
    {
        private const int ConfirmCountdownSeconds = 60;
        private readonly string _targetHost;
        private readonly Label _titleLabel;
        private readonly Label _targetLabel;
        private readonly FluentCard _pillCard;
        private readonly Label _pillLabel;
        private readonly FluentVerificationCodeBox _codeBox;
        private readonly FluentCard _statusCard;
        private readonly Label _statusLabel;
        private readonly FluentButton _actionButton;
        private readonly System.Windows.Forms.Timer _countdownTimer;
        private readonly System.Windows.Forms.Timer _connectPollTimer;

        private CancellationTokenSource _pairingCts;
        private int _secondsRemaining;
        private int _connectPollTicks;
        private string _pairedPeerName;
        private PairingChallengeInfo _lastChallenge;
        private string _lastFailureMessage;
        private bool _isRunning;
        private bool _transitioned;
        private CodeState _codeState = CodeState.Handshake;

        private enum CodeState
        {
            Handshake,
            Waiting,
            Success,
            Error,
        }

        internal override int WizardStepIndex => 2;

        public SetupPageIpPairing(string targetHost)
        {
            _targetHost = (targetHost ?? string.Empty).Trim();

            SuspendLayout();
            Name = "SetupPageIpPairing";
            BackButtonVisible = true;

            const AnchorStyles topWide = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            // Right-aligned security pill on the same row as the back button.
            _pillCard = MakeCard(new Rectangle(276, 14, 236, 26), subSurface: true, cornerRadius: 13f, anchor: AnchorStyles.Top | AnchorStyles.Right);
            _pillCard.Name = "pillCard";
            _pillLabel = MakeLabel("ECDH P-256 + AES-256-GCM", 8F, FontStyle.Bold, new Rectangle(0, 0, 236, 26), ContentAlignment.MiddleCenter, WizardLabelRole.Success, true, topWide, _pillCard);
            _pillLabel.Name = "pillLabel";
            SetBanner(_pillCard, _pillLabel, WizardBannerKind.Success);

            _titleLabel = MakeLabel(Loc.T("正在发起配对", "Starting Pairing"), 17F, FontStyle.Bold, new Rectangle(0, 52, 540, 36), ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide);
            _titleLabel.Name = "titleLabel";

            _targetLabel = MakeLabel(Loc.F("目标电脑：{0}", "Target PC: {0}", _targetHost), 9.25F, FontStyle.Regular, new Rectangle(28, 90, 484, 22), ContentAlignment.MiddleCenter, WizardLabelRole.Muted, false, topWide);
            _targetLabel.Name = "targetLabel";
            _targetLabel.AutoEllipsis = true;

            _codeBox = new FluentVerificationCodeBox
            {
                Name = "codeBox",
                Bounds = S(new Rectangle(28, 126, 484, 150)),
                Anchor = topWide,
                ShowBadge = false,
                CaptionText = Loc.T("正在建立安全握手...", "Establishing secure handshake..."),
                CodeText = "··· ···",
                StatusText = string.Empty,
            };
            Controls.Add(_codeBox);

            _statusCard = MakeCard(new Rectangle(28, 292, 484, 84), subSurface: true);
            _statusCard.Name = "statusCard";
            _statusLabel = MakeLabel(Loc.F("正在连接「{0}」...", "Connecting to \"{0}\"...", _targetHost), 9.5F, FontStyle.Regular, new Rectangle(16, 8, 452, 68), ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide, _statusCard);
            _statusLabel.Name = "statusLabel";
            SetBanner(_statusCard, _statusLabel, WizardBannerKind.Info);

            _actionButton = MakeButton(Loc.T("取消配对", "Cancel"), FluentButtonVariant.Secondary, new Rectangle(28, 396, 484, 46), ActionButtonClick, topWide, 10.5F, FontStyle.Bold);
            _actionButton.Name = "actionButton";

            _countdownTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _countdownTimer.Tick += CountdownTimerTick;

            _connectPollTimer = new System.Windows.Forms.Timer { Interval = 250 };
            _connectPollTimer.Tick += ConnectPollTimerTick;

            ResumeLayout(false);
        }

        internal override void ApplyTheme(ThemePalette palette)
        {
            base.ApplyTheme(palette);
            RefreshCodeColor();
        }

        internal override void ApplyLanguage()
        {
            base.ApplyLanguage();
            switch (_codeState)
            {
                case CodeState.Handshake:
                    _titleLabel.Text = Loc.T("正在发起配对", "Starting Pairing");
                    _targetLabel.Text = Loc.F("目标电脑：{0}", "Target PC: {0}", _targetHost);
                    _codeBox.CaptionText = Loc.T("正在建立安全握手...", "Establishing secure handshake...");
                    _statusLabel.Text = Loc.F("正在连接「{0}」...", "Connecting to \"{0}\"...", _targetHost);
                    _actionButton.Text = Loc.T("取消配对", "Cancel");
                    break;
                case CodeState.Waiting:
                    _titleLabel.Text = Loc.T("等待对方确认", "Waiting for Confirmation");
                    if (_lastChallenge != null)
                    {
                        _targetLabel.Text = Loc.F("对方电脑：{0}（{1}）", "Peer PC: {0} ({1})", _lastChallenge.PeerMachineName, _lastChallenge.PeerIp);
                        SetStatus(
                            Loc.F("请在对方电脑「{0}」上核对验证码并点击「同意配对」。", "Verify the code on \"{0}\" and click Accept.", _lastChallenge.PeerMachineName),
                            WizardBannerKind.Info);
                    }

                    _codeBox.CaptionText = Loc.T("配对验证码（请确认对方屏幕显示相同数字）", "Verification Code (match with peer screen)");
                    _codeBox.StatusText = _secondsRemaining > 0
                        ? Loc.F("等待对方点击「同意配对」（剩余 {0}s）", "Waiting for peer to accept ({0}s left)", _secondsRemaining)
                        : Loc.T("等待超时...", "Timed out...");
                    _actionButton.Text = Loc.T("取消配对", "Cancel");
                    break;
                case CodeState.Success:
                    _titleLabel.Text = Loc.T("对方已确认", "Confirmed by Peer");
                    _codeBox.CaptionText = Loc.T("安全密钥同步完成", "Security Key Synced");
                    SetStatus(
                        Loc.F("对方已确认，正在与「{0}」建立加密连接...", "Confirmed. Connecting securely to \"{0}\"...", _pairedPeerName),
                        WizardBannerKind.Success);
                    break;
                case CodeState.Error:
                    _titleLabel.Text = Loc.T("配对未完成", "Pairing Incomplete");
                    _codeBox.CaptionText = Loc.T("配对失败", "Pairing Failed");
                    SetStatus(
                        string.IsNullOrWhiteSpace(_lastFailureMessage)
                            ? Loc.T("配对失败，请确认两台电脑均已运行桌无界后重试。", "Pairing failed. Make sure DWB is running on both PCs and try again.")
                            : _lastFailureMessage,
                        WizardBannerKind.Error);
                    _actionButton.Text = Loc.T("重新发起配对", "Try Again");
                    break;
            }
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

        private static string FormatCode(string code)
        {
            string trimmed = (code ?? string.Empty).Trim();
            if (trimmed.Length == 6 && trimmed.IndexOf(' ') < 0)
            {
                return trimmed.Substring(0, 3) + " " + trimmed.Substring(3);
            }

            return trimmed;
        }

        private void SetCodeState(CodeState state)
        {
            _codeState = state;
            RefreshCodeColor();
        }

        private void RefreshCodeColor()
        {
            ThemePalette p = Palette;
            _codeBox.CodeColorOverride = _codeState switch
            {
                CodeState.Success => p.Success,
                CodeState.Error => p.Error,
                _ => (Color?)null,
            };
        }

        private void SetStatus(string text, WizardBannerKind kind)
        {
            _statusLabel.Text = text;
            SetBanner(_statusCard, _statusLabel, kind);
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

            _titleLabel.Text = Loc.T("正在发起配对", "Starting Pairing");
            _codeBox.CaptionText = Loc.T("正在建立安全握手...", "Establishing secure handshake...");
            _codeBox.CodeText = "··· ···";
            _codeBox.StatusText = string.Empty;
            SetCodeState(CodeState.Handshake);
            SetStatus(Loc.F("正在连接「{0}」...", "Connecting to \"{0}\"...", _targetHost), WizardBannerKind.Info);
            _actionButton.Variant = FluentButtonVariant.Secondary;
            _actionButton.Text = Loc.T("取消配对", "Cancel");

            _ = Task.Run(async () =>
            {
                var result = await PairingManager.StartOutgoingPairingAsync(
                    _targetHost,
                    status => RunOnUi(() =>
                    {
                        if (!_transitioned && _isRunning)
                        {
                            SetStatus(status, WizardBannerKind.Info);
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

            _lastChallenge = challenge;
            _titleLabel.Text = Loc.T("等待对方确认", "Waiting for Confirmation");
            _targetLabel.Text = Loc.F("对方电脑：{0}（{1}）", "Peer PC: {0} ({1})", challenge.PeerMachineName, challenge.PeerIp);
            _codeBox.CaptionText = Loc.T("配对验证码（请确认对方屏幕显示相同数字）", "Verification Code (match with peer screen)");
            _codeBox.CodeText = FormatCode(challenge.VerificationCode);
            SetCodeState(CodeState.Waiting);
            _secondsRemaining = ConfirmCountdownSeconds;
            _codeBox.StatusText = Loc.F("等待对方点击「同意配对」（剩余 {0}s）", "Waiting for peer to accept ({0}s left)", _secondsRemaining);
            SetStatus(Loc.F("请在对方电脑「{0}」上核对验证码并点击「同意配对」。", "Verify the code on \"{0}\" and click Accept.", challenge.PeerMachineName), WizardBannerKind.Info);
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
                _codeBox.StatusText = Loc.F("等待对方点击「同意配对」（剩余 {0}s）", "Waiting for peer to accept ({0}s left)", _secondsRemaining);
            }
            else
            {
                _codeBox.StatusText = Loc.T("等待超时...", "Timed out...");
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
                _titleLabel.Text = Loc.T("对方已确认", "Confirmed by Peer");
                _codeBox.CaptionText = Loc.T("安全密钥同步完成", "Security Key Synced");
                _codeBox.CodeText = "✓";
                _codeBox.StatusText = string.Empty;
                SetCodeState(CodeState.Success);
                SetStatus(Loc.F("对方已确认，正在与「{0}」建立加密连接...", "Confirmed. Connecting securely to \"{0}\"...", _pairedPeerName), WizardBannerKind.Success);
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

            _lastFailureMessage = result.ErrorMessage;
            _titleLabel.Text = Loc.T("配对未完成", "Pairing Incomplete");
            _codeBox.CaptionText = Loc.T("配对失败", "Pairing Failed");
            _codeBox.CodeText = "✕";
            _codeBox.StatusText = string.Empty;
            SetCodeState(CodeState.Error);
            SetStatus(
                string.IsNullOrWhiteSpace(result.ErrorMessage)
                    ? Loc.T("配对失败，请确认两台电脑均已运行桌无界后重试。", "Pairing failed. Make sure DWB is running on both PCs and try again.")
                    : result.ErrorMessage,
                WizardBannerKind.Error);
            _actionButton.Variant = FluentButtonVariant.Success;
            _actionButton.Text = Loc.T("重新发起配对", "Try Again");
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
