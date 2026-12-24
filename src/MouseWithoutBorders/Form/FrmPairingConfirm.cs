// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    internal sealed class FrmPairingConfirm : System.Windows.Forms.Form
    {
        private const int TimeoutSeconds = 60;
        private const string PortBadgeText = "15101";

        private readonly PairingChallengeInfo _challenge;
        private readonly TaskCompletionSource<PairingUserDecision> _tcs;
        private readonly System.Windows.Forms.Timer _countdownTimer;
        private readonly FluentButton _acceptButton;
        private readonly FluentButton _rejectButton;
        private readonly CancellationTokenRegistration _cancelRegistration;
        private readonly BannerPanel _banner;
        private readonly Label _peerNameLabel;
        private readonly Label _peerIpLabel;
        private readonly FluentVerificationCodeBox _codeBox;
        private readonly Label _noteLabel;
        private readonly List<Font> _ownedFonts = new();
        private Icon _ownedIcon;
        private int _secondsRemaining = TimeoutSeconds;
        private int _completed;

        private FrmPairingConfirm(
            PairingChallengeInfo challenge,
            TaskCompletionSource<PairingUserDecision> tcs,
            CancellationToken remoteCancelToken)
        {
            _challenge = challenge;
            _tcs = tcs;

            SuspendLayout();

            Text = Loc.T("桌无界 - 配对确认", "DWB - Pairing Confirmation");
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ShowInTaskbar = true;
            DoubleBuffered = true;
            ClientSize = new Size(440, 360);
            Font = Own(ThemePalette.CreateUiFont(9.5F));

            try
            {
                _ownedIcon = DwbIconFactory.CreateAppIcon();
                Icon = _ownedIcon;
            }
            catch
            {
                // Icon is cosmetic only.
            }

            ThemeManager.ApplyFormChrome(this);
            ThemePalette palette = ThemeManager.Current;

            // Accent header banner
            _banner = new BannerPanel(Own(ThemePalette.CreateUiFont(14F, FontStyle.Bold)), Own(ThemePalette.CreateUiFont(9F)), Own(ThemePalette.CreateMonoFont(9F, FontStyle.Bold)))
            {
                Dock = DockStyle.Top,
                Height = 64,
                TitleText = Loc.T("收到电脑配对请求", "Incoming Pairing Request"),
                SubtitleText = Loc.T("桌无界 - 配对确认", "DWB - Pairing Confirmation"),
                BadgeText = PortBadgeText,
            };

            // Peer info
            _peerNameLabel = new Label
            {
                Text = Loc.F("对方电脑：{0}", "Peer PC: {0}", challenge.PeerMachineName),
                Font = Own(ThemePalette.CreateUiFont(10.5F, FontStyle.Bold)),
                ForeColor = palette.Text,
                BackColor = Color.Transparent,
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(24, 80),
                Size = new Size(392, 24),
            };

            _peerIpLabel = new Label
            {
                Text = Loc.F("对方 IP 地址：{0}", "Peer IP: {0}", challenge.PeerIp != null ? challenge.PeerIp.ToString() : Loc.T("未知", "Unknown")),
                Font = Own(ThemePalette.CreateMonoFont(9.5F)),
                ForeColor = palette.MutedText,
                BackColor = Color.Transparent,
                AutoSize = false,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(24, 106),
                Size = new Size(392, 22),
            };

            // Verification code card
            _codeBox = new FluentVerificationCodeBox
            {
                CaptionText = Loc.T("配对验证码（请与对方屏幕显示的数字核对一致）", "Verification Code (match with the other screen)"),
                CodeText = challenge.VerificationCode,
                BadgeText = "ECDH P-256 + HKDF-SHA256",
                StatusText = string.Empty,
                Location = new Point(24, 138),
                Size = new Size(392, 100),
            };

            // Context note
            _noteLabel = new Label
            {
                Text = challenge.WillAdoptPeerKey
                    ? Loc.T("同意后将自动同步对方的加密密钥并建立连接。", "Accepting will sync the peer's security key and connect automatically.")
                    : Loc.T("同意后将自动把本机加密密钥安全同步给对方并建立连接。", "Accepting will securely share this PC's key and connect automatically."),
                Font = Own(ThemePalette.CreateUiFont(9F)),
                ForeColor = palette.MutedText,
                BackColor = Color.Transparent,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(24, 248),
                Size = new Size(392, 36),
            };

            // Action buttons (equal width)
            _acceptButton = new FluentButton
            {
                Variant = FluentButtonVariant.Success,
                Text = Loc.F("同意配对 ({0}s)", "Accept ({0}s)", _secondsRemaining),
                Font = Own(ThemePalette.CreateUiFont(10F, FontStyle.Bold)),
                Location = new Point(24, 296),
                Size = new Size(190, 40),
                TabIndex = 0,
            };
            _acceptButton.Click += (_, _) => Finish(PairingUserDecision.Accept);

            _rejectButton = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Text = Loc.T("拒绝", "Decline"),
                Font = Own(ThemePalette.CreateUiFont(10F)),
                Location = new Point(226, 296),
                Size = new Size(190, 40),
                TabIndex = 1,
            };
            _rejectButton.Click += (_, _) => Finish(PairingUserDecision.Reject);

            AcceptButton = _acceptButton;
            CancelButton = _rejectButton;

            Controls.Add(_banner);
            Controls.Add(_peerNameLabel);
            Controls.Add(_peerIpLabel);
            Controls.Add(_codeBox);
            Controls.Add(_noteLabel);
            Controls.Add(_acceptButton);
            Controls.Add(_rejectButton);

            ThemeManager.ApplyThemeRecursive(this);
            ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
            LanguageManager.LanguageChanged += LanguageManager_LanguageChanged;

            ResumeLayout(false);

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
                    _acceptButton.Text = Loc.F("同意配对 ({0}s)", "Accept ({0}s)", _secondsRemaining);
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
                ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
                LanguageManager.LanguageChanged -= LanguageManager_LanguageChanged;
                _cancelRegistration.Dispose();
                _countdownTimer?.Dispose();
            }

            base.Dispose(disposing);

            if (disposing)
            {
                _ownedIcon?.Dispose();
                _ownedIcon = null;

                foreach (Font font in _ownedFonts)
                {
                    font.Dispose();
                }

                _ownedFonts.Clear();
            }
        }

        private void LanguageManager_LanguageChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new MethodInvoker(ApplyLanguage));
                }
                catch (InvalidOperationException)
                {
                }

                return;
            }

            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            if (IsDisposed)
            {
                return;
            }

            Text = Loc.T("桌无界 - 配对确认", "DWB - Pairing Confirmation");
            _banner.TitleText = Loc.T("收到电脑配对请求", "Incoming Pairing Request");
            _banner.SubtitleText = Loc.T("桌无界 - 配对确认", "DWB - Pairing Confirmation");
            _banner.Invalidate();
            _peerNameLabel.Text = Loc.F("对方电脑：{0}", "Peer PC: {0}", _challenge.PeerMachineName);
            _peerIpLabel.Text = Loc.F("对方 IP 地址：{0}", "Peer IP: {0}", _challenge.PeerIp != null ? _challenge.PeerIp.ToString() : Loc.T("未知", "Unknown"));
            _codeBox.CaptionText = Loc.T("配对验证码（请与对方屏幕显示的数字核对一致）", "Verification Code (match with the other screen)");
            _noteLabel.Text = _challenge.WillAdoptPeerKey
                ? Loc.T("同意后将自动同步对方的加密密钥并建立连接。", "Accepting will sync the peer's security key and connect automatically.")
                : Loc.T("同意后将自动把本机加密密钥安全同步给对方并建立连接。", "Accepting will securely share this PC's key and connect automatically.");
            _acceptButton.Text = Loc.F("同意配对 ({0}s)", "Accept ({0}s)", _secondsRemaining);
            _rejectButton.Text = Loc.T("拒绝", "Decline");
            Invalidate(true);
        }

        private Font Own(Font font)
        {
            _ownedFonts.Add(font);
            return font;
        }

        private void ThemeManager_ThemeChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new MethodInvoker(ApplyCurrentTheme));
                }
                catch (InvalidOperationException)
                {
                    // Form is going away.
                }

                return;
            }

            ApplyCurrentTheme();
        }

        private void ApplyCurrentTheme()
        {
            if (IsDisposed)
            {
                return;
            }

            ThemeManager.ApplyFormChrome(this);
            ThemePalette palette = ThemeManager.Current;
            _peerNameLabel.ForeColor = palette.Text;
            _peerIpLabel.ForeColor = palette.MutedText;
            _noteLabel.ForeColor = palette.MutedText;
            ThemeManager.ApplyThemeRecursive(this, palette);
            _banner.Invalidate();
            Invalidate(true);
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

        /// <summary>
        /// Creates a detached (not shown) form wired to a dummy completion source. Used for visual
        /// verification / screenshots without involving a live pairing flow.
        /// </summary>
        internal static FrmPairingConfirm CreatePreviewForm(PairingChallengeInfo challenge, CancellationToken token = default)
        {
            var tcs = new TaskCompletionSource<PairingUserDecision>(TaskCreationOptions.RunContinuationsAsynchronously);
            return new FrmPairingConfirm(challenge, tcs, token);
        }

        private sealed class BannerPanel : Panel
        {
            private readonly Font _titleFont;
            private readonly Font _subtitleFont;
            private readonly Font _badgeFont;

            internal BannerPanel(Font titleFont, Font subtitleFont, Font badgeFont)
            {
                _titleFont = titleFont;
                _subtitleFont = subtitleFont;
                _badgeFont = badgeFont;
                DoubleBuffered = true;
                ResizeRedraw = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            }

            internal string TitleText { get; set; } = string.Empty;

            internal string SubtitleText { get; set; } = string.Empty;

            internal string BadgeText { get; set; } = string.Empty;

            protected override void OnPaint(PaintEventArgs e)
            {
                ThemePalette palette = ThemeManager.Current;
                Graphics g = e.Graphics;
                g.Clear(palette.Accent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                float scale = DeviceDpi / 96F;
                float pad = 20F * scale;
                float emblem = 34F * scale;
                float emblemY = (Height - emblem) / 2F;

                // Crisp translucent emblem plate + infinity glyph
                var plate = new RectangleF(pad, emblemY, emblem, emblem);
                using (GraphicsPath plateRect = RoundedRect(plate, 8F * scale))
                using (var plateBrush = new SolidBrush(Color.FromArgb(46, palette.AccentFore)))
                {
                    g.FillPath(plateBrush, plateRect);
                }

                var glyph = new RectangleF(plate.X + (4F * scale), plate.Y + (7F * scale), plate.Width - (8F * scale), plate.Height - (14F * scale));
                DwbIconFactory.DrawInfinityGlyph(g, glyph, palette.AccentFore, palette.AccentFore);

                // Title + subtitle
                float textX = pad + emblem + (12F * scale);
                float textRight = Width - pad - (BadgeText.Length > 0 ? 72F * scale : 0F);
                var titleRect = new Rectangle((int)textX, (int)(emblemY - (3F * scale)), Math.Max(10, (int)(textRight - textX)), (int)(22F * scale));
                var subRect = new Rectangle((int)textX, (int)(emblemY + (21F * scale)), Math.Max(10, (int)(textRight - textX)), (int)(16F * scale));
                TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
                TextRenderer.DrawText(g, TitleText, _titleFont, titleRect, palette.AccentFore, flags);
                TextRenderer.DrawText(g, SubtitleText, _subtitleFont, subRect, Blend(palette.AccentFore, palette.Accent, 0.82F), flags);

                // Port badge (right)
                if (BadgeText.Length > 0)
                {
                    float badgeW = 58F * scale;
                    float badgeH = 24F * scale;
                    var badge = new RectangleF(Width - pad - badgeW, (Height - badgeH) / 2F, badgeW, badgeH);
                    using (GraphicsPath badgePath = RoundedRect(badge, badgeH / 2F))
                    using (var fill = new SolidBrush(Color.FromArgb(40, palette.AccentFore)))
                    using (var pen = new Pen(Color.FromArgb(110, palette.AccentFore), Math.Max(1F, scale)))
                    {
                        g.FillPath(fill, badgePath);
                        g.DrawPath(pen, badgePath);
                    }

                    TextRenderer.DrawText(
                        g,
                        BadgeText,
                        _badgeFont,
                        Rectangle.Round(badge),
                        palette.AccentFore,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }

            private static Color Blend(Color fore, Color back, float amount)
            {
                return Color.FromArgb(
                    (int)((fore.R * amount) + (back.R * (1F - amount))),
                    (int)((fore.G * amount) + (back.G * (1F - amount))),
                    (int)((fore.B * amount) + (back.B * (1F - amount))));
            }

            private static GraphicsPath RoundedRect(RectangleF r, float radius)
            {
                float d = Math.Min(radius * 2F, Math.Min(r.Width, r.Height));
                var path = new GraphicsPath();
                path.AddArc(r.X, r.Y, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                return path;
            }
        }
    }
}
