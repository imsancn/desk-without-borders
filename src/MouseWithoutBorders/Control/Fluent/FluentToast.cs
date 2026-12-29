// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Controls.Fluent;

internal enum FluentToastTone
{
    Info,
    Success,
    Warning,
    Error,
}

internal sealed class FluentToast : System.Windows.Forms.Form, IThemeAware
{
    private const int WsExLayered = 0x00080000;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExTopMost = 0x00000008;
    private const int WsExNoActivate = 0x08000000;
    private const int WmMouseActivate = 0x0021;
    private const int MaNoActivate = 3;

    private const int TimerIntervalMs = 16;
    private const int FadeInDurationMs = 160;
    private const int FadeOutDurationMs = 150;
    private const int MinDurationMs = 1600;
    private const int MaxDurationMs = 15000;
    private const int ProgressRenderIntervalMs = 32;

    private enum ToastPhase
    {
        Hidden,
        FadeIn,
        Visible,
        FadeOut,
    }

    private readonly System.Windows.Forms.Form _owner;
    private readonly Control _anchorControl;
    private readonly Timer _animTimer;

    private ThemePalette _palette = ThemeManager.Current;
    private FluentToastTone _tone = FluentToastTone.Info;
    private string _title = string.Empty;
    private string _message = string.Empty;
    private ToastPhase _phase = ToastPhase.Hidden;

    private int _durationMs = 3000;
    private float _remainingMs;
    private float _phaseElapsedMs;
    private float _alpha;
    private float _fadeOutStartAlpha;
    private long _lastTickMs;
    private long _lastProgressRenderTickMs;

    private Bitmap _renderedBitmap;
    private RectangleF _cardRect;
    private RectangleF _closeRect;
    private Padding _shadowPadding;
    private float _dpiScale = 1f;
    private bool _cardHovered;
    private bool _closeHovered;
    private bool _ownerHooked;
    private bool _themeHooked;

    internal FluentToast(System.Windows.Forms.Form owner = null, Control anchorControl = null)
    {
        _owner = owner;
        _anchorControl = anchorControl;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        ControlBox = false;
        MinimizeBox = false;
        MaximizeBox = false;
        DoubleBuffered = false;

        _animTimer = new Timer
        {
            Interval = TimerIntervalMs,
        };
        _animTimer.Tick += OnAnimationTick;

        HookEvents();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WsExLayered | WsExToolWindow | WsExNoActivate;
            if (_owner == null)
            {
                cp.ExStyle |= WsExTopMost;
            }

            return cp;
        }
    }

    internal void ShowMessage(ToolTipIcon icon, string message, int durationMs, string title = null)
    {
        FluentToastTone tone = icon switch
        {
            ToolTipIcon.Warning => FluentToastTone.Warning,
            ToolTipIcon.Error => FluentToastTone.Error,
            _ => FluentToastTone.Info,
        };

        ShowMessage(tone, message, durationMs, title);
    }

    internal void ShowMessage(FluentToastTone tone, string message, int durationMs, string title = null)
    {
        if (IsDisposed || !IsOwnerUsable())
        {
            return;
        }

        string trimmed = (message ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        int effectiveDuration = Math.Clamp(durationMs, MinDurationMs, MaxDurationMs);
        bool alreadyShowing = Visible && (_phase == ToastPhase.Visible || _phase == ToastPhase.FadeIn);

        _tone = tone;
        _title = (title ?? string.Empty).Trim();
        _message = trimmed;
        _durationMs = effectiveDuration;
        _remainingMs = effectiveDuration;
        _phaseElapsedMs = 0f;
        _lastTickMs = Environment.TickCount64;
        _lastProgressRenderTickMs = _lastTickMs;

        if (alreadyShowing)
        {
            _phase = ToastPhase.Visible;
            _alpha = 1f;
        }
        else
        {
            _phase = ToastPhase.FadeIn;
            _alpha = 0f;
            _cardHovered = false;
            _closeHovered = false;
        }

        RenderBitmap();
        if (_renderedBitmap == null)
        {
            return;
        }

        if (!Visible)
        {
            if (_owner != null)
            {
                Show(_owner);
            }
            else
            {
                Show();
            }
        }

        if (alreadyShowing)
        {
            RefreshHoverStateFromCursor();
        }

        PushLayeredWindow();
        if (!_animTimer.Enabled)
        {
            _animTimer.Start();
        }
    }

    internal void Dismiss()
    {
        if (IsDisposed || !Visible || _phase == ToastPhase.Hidden || _phase == ToastPhase.FadeOut)
        {
            return;
        }

        _phase = ToastPhase.FadeOut;
        _phaseElapsedMs = 0f;
        _fadeOutStartAlpha = _alpha;
        _lastTickMs = Environment.TickCount64;
        if (!_animTimer.Enabled)
        {
            _animTimer.Start();
        }
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        if (IsDisposed || !Visible || _phase == ToastPhase.Hidden)
        {
            return;
        }

        RenderBitmap();
        PushLayeredWindow();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmMouseActivate)
        {
            m.Result = (IntPtr)MaNoActivate;
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsDisposed || !Visible)
        {
            return;
        }

        bool cardHovered = _cardRect.Contains(e.Location);
        bool closeHovered = _closeRect.Contains(e.Location);
        _cardHovered = cardHovered;

        if (closeHovered != _closeHovered)
        {
            _closeHovered = closeHovered;
            Cursor = _closeHovered ? Cursors.Hand : Cursors.Default;
            RenderBitmap();
            PushLayeredWindow();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (IsDisposed)
        {
            return;
        }

        _cardHovered = false;
        if (_closeHovered)
        {
            _closeHovered = false;
            Cursor = Cursors.Default;
            if (Visible && _phase != ToastPhase.Hidden)
            {
                RenderBitmap();
                PushLayeredWindow();
            }
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (IsDisposed || !Visible)
        {
            return;
        }

        if (e.Button == MouseButtons.Right ||
            (e.Button == MouseButtons.Left && _closeRect.Contains(e.Location)))
        {
            Dismiss();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            UnhookEvents();
            _animTimer.Stop();
            _animTimer.Tick -= OnAnimationTick;
            _animTimer.Dispose();
            DisposeRenderedBitmap();
        }

        base.Dispose(disposing);
    }

    private void HookEvents()
    {
        if (_owner != null && !_ownerHooked)
        {
            _owner.LocationChanged += OnOwnerMovedOrResized;
            _owner.SizeChanged += OnOwnerMovedOrResized;
            _owner.VisibleChanged += OnOwnerVisibleChanged;
            _owner.FormClosing += OnOwnerFormClosing;
            _ownerHooked = true;
        }

        if (!_themeHooked)
        {
            ThemeManager.ThemeChanged += OnThemeChanged;
            _themeHooked = true;
        }
    }

    private void UnhookEvents()
    {
        if (_owner != null && _ownerHooked)
        {
            _owner.LocationChanged -= OnOwnerMovedOrResized;
            _owner.SizeChanged -= OnOwnerMovedOrResized;
            _owner.VisibleChanged -= OnOwnerVisibleChanged;
            _owner.FormClosing -= OnOwnerFormClosing;
            _ownerHooked = false;
        }

        if (_themeHooked)
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            _themeHooked = false;
        }
    }

    private void OnOwnerMovedOrResized(object sender, EventArgs e)
    {
        if (IsDisposed || !Visible)
        {
            return;
        }

        if (!IsOwnerUsable())
        {
            HideImmediately();
            return;
        }

        PushLayeredWindow();
    }

    private void OnOwnerVisibleChanged(object sender, EventArgs e)
    {
        if (IsDisposed || !Visible)
        {
            return;
        }

        if (!IsOwnerUsable())
        {
            HideImmediately();
        }
    }

    private void OnOwnerFormClosing(object sender, FormClosingEventArgs e)
    {
        if (!IsDisposed)
        {
            HideImmediately();
            UnhookEvents();
        }
    }

    private void OnThemeChanged(object sender, EventArgs e)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            if (!IsHandleCreated)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (!IsDisposed)
                    {
                        ApplyTheme(ThemeManager.Current);
                    }
                }));
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }

            return;
        }

        ApplyTheme(ThemeManager.Current);
    }

    private void OnAnimationTick(object sender, EventArgs e)
    {
        if (IsDisposed || !Visible || !IsOwnerUsable())
        {
            HideImmediately();
            return;
        }

        long now = Environment.TickCount64;
        float dt = Math.Clamp((float)(now - _lastTickMs), 1f, 100f);
        _lastTickMs = now;

        switch (_phase)
        {
            case ToastPhase.FadeIn:
                _phaseElapsedMs += dt;
                float inProgress = Math.Clamp(_phaseElapsedMs / FadeInDurationMs, 0f, 1f);
                _alpha = EaseOutCubic(inProgress);
                if (inProgress >= 1f)
                {
                    _phase = ToastPhase.Visible;
                    _alpha = 1f;
                    _phaseElapsedMs = 0f;
                }

                PushLayeredWindow();
                break;

            case ToastPhase.Visible:
                if (_cardHovered)
                {
                    return;
                }

                _remainingMs = Math.Max(0f, _remainingMs - dt);
                if (_remainingMs <= 0f)
                {
                    _phase = ToastPhase.FadeOut;
                    _phaseElapsedMs = 0f;
                    _fadeOutStartAlpha = _alpha;
                    RenderBitmap();
                    PushLayeredWindow();
                    return;
                }

                if (now - _lastProgressRenderTickMs >= ProgressRenderIntervalMs)
                {
                    _lastProgressRenderTickMs = now;
                    RenderBitmap();
                    PushLayeredWindow();
                }

                break;

            case ToastPhase.FadeOut:
                _phaseElapsedMs += dt;
                float outProgress = Math.Clamp(_phaseElapsedMs / FadeOutDurationMs, 0f, 1f);
                _alpha = _fadeOutStartAlpha * (1f - (outProgress * outProgress));
                if (outProgress >= 1f)
                {
                    HideImmediately();
                    return;
                }

                PushLayeredWindow();
                break;

            default:
                HideImmediately();
                break;
        }
    }

    private void HideImmediately()
    {
        _animTimer.Stop();
        _phase = ToastPhase.Hidden;
        _alpha = 0f;
        _cardHovered = false;
        _closeHovered = false;
        Cursor = Cursors.Default;
        if (!IsDisposed && Visible)
        {
            Hide();
        }
    }

    private bool IsOwnerUsable()
    {
        if (_owner == null)
        {
            return true;
        }

        return !_owner.IsDisposed &&
               _owner.IsHandleCreated &&
               _owner.Visible &&
               _owner.WindowState != FormWindowState.Minimized;
    }

    private Control GetAnchorControl()
    {
        if (_owner == null)
        {
            return null;
        }

        if (_anchorControl != null &&
            !_anchorControl.IsDisposed &&
            _anchorControl.IsHandleCreated &&
            _anchorControl.Visible &&
            _anchorControl.ClientSize.Width > 0 &&
            _anchorControl.ClientSize.Height > 0)
        {
            return _anchorControl;
        }

        return _owner;
    }

    private float ResolveDpi()
    {
        if (_owner != null && !_owner.IsDisposed && _owner.DeviceDpi > 0)
        {
            return _owner.DeviceDpi;
        }

        if (IsHandleCreated && DeviceDpi > 0)
        {
            return DeviceDpi;
        }

        try
        {
            using Graphics g = Graphics.FromHwnd(IntPtr.Zero);
            if (g.DpiX > 0)
            {
                return g.DpiX;
            }
        }
        catch
        {
            // Fall back to 96 DPI.
        }

        return 96f;
    }

    private int S(int px, float scale) => (int)Math.Round(px * scale);

    private void RefreshHoverStateFromCursor()
    {
        if (!Visible || _renderedBitmap == null)
        {
            _cardHovered = false;
            _closeHovered = false;
            return;
        }

        Point local = PointToClient(Cursor.Position);
        _cardHovered = _cardRect.Contains(local);
        bool nextCloseHovered = _closeRect.Contains(local);
        if (nextCloseHovered != _closeHovered)
        {
            _closeHovered = nextCloseHovered;
            Cursor = _closeHovered ? Cursors.Hand : Cursors.Default;
            RenderBitmap();
        }
    }

    private void RenderBitmap()
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        float dpi = ResolveDpi();
        float s = dpi / 96f;
        _dpiScale = s;

        Control anchor = GetAnchorControl();
        int anchorWidth = anchor != null ? anchor.ClientSize.Width : 600;

        int padLeft = S(12, s);
        int padRight = S(12, s);
        int padTop = S(8, s);
        int padBottom = S(16, s);
        _shadowPadding = new Padding(padLeft, padTop, padRight, padBottom);

        float cornerRadius = 10f * s;
        float accentBarInsetX = 4f * s;
        float accentBarWidth = 3f * s;
        float accentBarInsetY = 8f * s;

        float iconAreaLeft = 14f * s;
        float iconSize = 22f * s;
        float iconToTextGap = 10f * s;
        float textToCloseGap = 8f * s;
        float closeSize = 24f * s;
        float closeRightMargin = 8f * s;
        float verticalPad = 12f * s;
        float progressHeight = 2f * s;
        float titleGap = 3f * s;
        bool hasTitle = !string.IsNullOrEmpty(_title);

        float chromeWidth = iconAreaLeft + iconSize + iconToTextGap + textToCloseGap + closeSize + closeRightMargin;
        int minCardW = S(220, s);
        int maxCardW = _owner == null
            ? S(360, s)
            : Math.Min(S(420, s), Math.Max(S(240, s), anchorWidth - S(32, s)));
        if (maxCardW < minCardW)
        {
            maxCardW = minCardW;
        }

        float maxTextWidth = Math.Max(80f * s, maxCardW - chromeWidth);
        float fontSizePx = 9.25f * dpi / 72f;
        float titleFontSizePx = 8.5f * dpi / 72f;

        using var font = new Font("Microsoft YaHei UI", fontSizePx, FontStyle.Regular, GraphicsUnit.Pixel);
        using var titleFont = hasTitle
            ? new Font("Microsoft YaHei UI", titleFontSizePx, FontStyle.Bold, GraphicsUnit.Pixel)
            : null;
        using var stringFormat = new StringFormat(StringFormat.GenericTypographic)
        {
            Trimming = StringTrimming.None,
            FormatFlags = StringFormatFlags.LineLimit,
        };

        SizeF measuredTitle = SizeF.Empty;
        SizeF measuredText;
        float singleLineHeight;
        using (var measureBmp = new Bitmap(1, 1, PixelFormat.Format32bppPArgb))
        {
            measureBmp.SetResolution(dpi, dpi);
            using Graphics mg = Graphics.FromImage(measureBmp);
            mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (hasTitle)
            {
                measuredTitle = mg.MeasureString(_title, titleFont, new SizeF(maxTextWidth, 80f * s), stringFormat);
            }

            measuredText = mg.MeasureString(_message, font, new SizeF(maxTextWidth, 400f * s), stringFormat);
            singleLineHeight = mg.MeasureString("Ag", font, new SizeF(maxTextWidth, 100f * s), stringFormat).Height;
        }

        int titleW = hasTitle ? (int)Math.Ceiling(measuredTitle.Width) + S(4, s) : 0;
        int titleH = hasTitle ? (int)Math.Ceiling(measuredTitle.Height) + S(1, s) : 0;
        int textW = (int)Math.Ceiling(measuredText.Width) + S(4, s);
        int textH = (int)Math.Ceiling(measuredText.Height) + S(2, s);
        int contentW = Math.Max(titleW, textW);
        int contentH = hasTitle ? (int)Math.Ceiling(titleH + titleGap + textH) : textH;
        int cardW = Math.Clamp((int)Math.Ceiling(chromeWidth + contentW), minCardW, maxCardW);
        int cardH = Math.Max(S(46, s), (int)Math.Ceiling(Math.Max(iconSize, contentH) + (verticalPad * 2f) + progressHeight));

        int bmpW = cardW + padLeft + padRight;
        int bmpH = cardH + padTop + padBottom;

        var bmp = new Bitmap(bmpW, bmpH, PixelFormat.Format32bppPArgb);
        bmp.SetResolution(dpi, dpi);

        var cardRect = new RectangleF(padLeft, padTop, cardW, cardH);
        _cardRect = cardRect;

        bool isMultiLine = textH > (singleLineHeight * 1.35f);
        float iconX = cardRect.Left + iconAreaLeft;
        float iconY = isMultiLine
            ? cardRect.Top + verticalPad
            : cardRect.Top + ((cardRect.Height - progressHeight - iconSize) / 2f);
        var iconRect = new RectangleF(iconX, iconY, iconSize, iconSize);

        float textLeft = iconRect.Right + iconToTextGap;
        float closeX = cardRect.Right - closeRightMargin - closeSize;
        float closeY = isMultiLine
            ? cardRect.Top + verticalPad - ((closeSize - iconSize) / 2f)
            : cardRect.Top + ((cardRect.Height - progressHeight - closeSize) / 2f);
        _closeRect = new RectangleF(closeX, closeY, closeSize, closeSize);

        float availableTextWidth = Math.Max(40f * s, _closeRect.Left - textToCloseGap - textLeft);
        float contentTop = isMultiLine
            ? cardRect.Top + verticalPad
            : cardRect.Top + ((cardRect.Height - progressHeight - contentH) / 2f);
        var titleRect = hasTitle
            ? new RectangleF(textLeft, contentTop, availableTextWidth, titleH)
            : RectangleF.Empty;
        float messageTop = hasTitle ? (titleRect.Bottom + titleGap) : contentTop;
        var textRect = new RectangleF(textLeft, messageTop, availableTextWidth, Math.Max(textH, cardRect.Bottom - verticalPad - progressHeight - messageTop + (2f * s)));

        ResolveColors(p, _tone, out Color cardFill, out Color cardBorder, out Color semanticColor, out Color badgeFill);

        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            // Multi-pass soft drop shadow
            DrawShadow(g, cardRect, cornerRadius, s, p.IsDark);

            // Card fill & clipping region for bottom progress bar
            using (GraphicsPath cardPath = FluentGraphics.CreateRoundedRect(cardRect, cornerRadius))
            {
                using (var fillBrush = new SolidBrush(cardFill))
                {
                    g.FillPath(fillBrush, cardPath);
                }

                // Bottom progress bar clipped inside the rounded card
                float ratio = _durationMs > 0 ? Math.Clamp(_remainingMs / _durationMs, 0f, 1f) : 0f;
                if (ratio > 0.005f)
                {
                    GraphicsState state = g.Save();
                    try
                    {
                        g.SetClip(cardPath);
                        float barWidth = cardRect.Width * ratio;
                        var barRect = new RectangleF(cardRect.Left, cardRect.Bottom - progressHeight, barWidth, progressHeight);
                        using var barBrush = new SolidBrush(Color.FromArgb(p.IsDark ? 160 : 140, semanticColor));
                        g.FillRectangle(barBrush, barRect);
                    }
                    finally
                    {
                        g.Restore(state);
                    }
                }

                // Subtle inner top highlight in dark mode
                if (p.IsDark)
                {
                    GraphicsState state = g.Save();
                    try
                    {
                        g.SetClip(cardPath);
                        using var highlightPen = new Pen(Color.FromArgb(16, 255, 255, 255), 1f * s);
                        g.DrawLine(
                            highlightPen,
                            cardRect.Left + cornerRadius * 0.5f,
                            cardRect.Top + 0.5f * s,
                            cardRect.Right - cornerRadius * 0.5f,
                            cardRect.Top + 0.5f * s);
                    }
                    finally
                    {
                        g.Restore(state);
                    }
                }

                // Crisp 1px card border
                var borderRect = new RectangleF(
                    cardRect.X + (0.5f * s),
                    cardRect.Y + (0.5f * s),
                    cardRect.Width - (1f * s),
                    cardRect.Height - (1f * s));
                using GraphicsPath borderPath = FluentGraphics.CreateRoundedRect(borderRect, Math.Max(0f, cornerRadius - (0.5f * s)));
                using var borderPen = new Pen(cardBorder, 1f * s);
                g.DrawPath(borderPen, borderPath);
            }

            // Left semantic accent pill
            var accentRect = new RectangleF(
                cardRect.Left + accentBarInsetX,
                cardRect.Top + accentBarInsetY,
                accentBarWidth,
                Math.Max(12f * s, cardRect.Height - (accentBarInsetY * 2f)));
            using (GraphicsPath accentPath = FluentGraphics.CreateRoundedRect(accentRect, accentBarWidth / 2f))
            using (var accentBrush = new SolidBrush(semanticColor))
            {
                g.FillPath(accentBrush, accentPath);
            }

            // Circular semantic icon badge
            DrawToneIcon(g, iconRect, _tone, badgeFill, semanticColor, s);

            // Title & message text
            using (var textBrush = new SolidBrush(p.Text))
            {
                if (hasTitle)
                {
                    g.DrawString(_title, titleFont, textBrush, titleRect, stringFormat);
                }

                g.DrawString(_message, font, textBrush, textRect, stringFormat);
            }

            // Close button (×)
            DrawCloseButton(g, _closeRect, p, _closeHovered, s);
        }

        DisposeRenderedBitmap();
        _renderedBitmap = bmp;
    }

    private static void DrawShadow(Graphics g, RectangleF cardRect, float cornerRadius, float s, bool isDark)
    {
        float[] spreads = { 8f, 6f, 4f, 2f };
        float[] offsetYs = { 6f, 4.5f, 3f, 2f };
        int[] alphas = isDark ? new[] { 14, 24, 34, 48 } : new[] { 6, 10, 15, 22 };

        for (int i = 0; i < spreads.Length; i++)
        {
            float spread = spreads[i] * s;
            float dy = offsetYs[i] * s;
            var shadowRect = new RectangleF(
                cardRect.X - (spread * 0.5f),
                cardRect.Y + dy - (spread * 0.25f),
                cardRect.Width + spread,
                cardRect.Height + (spread * 0.7f));
            using GraphicsPath shadowPath = FluentGraphics.CreateRoundedRect(shadowRect, cornerRadius + (spread * 0.35f));
            using var shadowBrush = new SolidBrush(Color.FromArgb(alphas[i], 0, 0, 0));
            g.FillPath(shadowBrush, shadowPath);
        }
    }

    private static void DrawToneIcon(Graphics g, RectangleF rect, FluentToastTone tone, Color badgeFill, Color fg, float s)
    {
        using (var bgBrush = new SolidBrush(badgeFill))
        {
            g.FillEllipse(bgBrush, rect);
        }

        float cx = rect.Left + (rect.Width / 2f);
        float cy = rect.Top + (rect.Height / 2f);
        float stroke = Math.Max(1.4f, 1.75f * s);

        using var pen = new Pen(fg, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };

        switch (tone)
        {
            case FluentToastTone.Success:
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - (4.2f * s), cy + (0.3f * s)),
                    new PointF(cx - (1.0f * s), cy + (3.4f * s)),
                    new PointF(cx + (4.4f * s), cy - (3.0f * s)),
                });
                break;

            case FluentToastTone.Warning:
                g.DrawLine(pen, cx, cy - (4.2f * s), cx, cy + (0.8f * s));
                using (var dotBrush = new SolidBrush(fg))
                {
                    float r = 1.1f * s;
                    g.FillEllipse(dotBrush, cx - r, cy + (3.2f * s) - r, r * 2f, r * 2f);
                }

                break;

            case FluentToastTone.Error:
                float d = 3.6f * s;
                g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
                g.DrawLine(pen, cx + d, cy - d, cx - d, cy + d);
                break;

            default:
                using (var dotBrush = new SolidBrush(fg))
                {
                    float r = 1.1f * s;
                    g.FillEllipse(dotBrush, cx - r, cy - (4.0f * s) - r, r * 2f, r * 2f);
                }

                g.DrawLine(pen, cx, cy - (0.8f * s), cx, cy + (4.2f * s));
                break;
        }
    }

    private static void DrawCloseButton(Graphics g, RectangleF rect, ThemePalette p, bool hovered, float s)
    {
        if (hovered)
        {
            using GraphicsPath hoverPath = FluentGraphics.CreateRoundedRect(rect, 5f * s);
            using var hoverBrush = new SolidBrush(p.HoverBg);
            g.FillPath(hoverBrush, hoverPath);
        }

        float cx = rect.Left + (rect.Width / 2f);
        float cy = rect.Top + (rect.Height / 2f);
        float d = 4f * s;
        using var pen = new Pen(hovered ? p.Text : p.MutedText, Math.Max(1.2f, 1.35f * s))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
        g.DrawLine(pen, cx + d, cy - d, cx - d, cy + d);
    }

    private static void ResolveColors(
        ThemePalette p,
        FluentToastTone tone,
        out Color cardFill,
        out Color cardBorder,
        out Color semanticColor,
        out Color badgeFill)
    {
        cardFill = p.IsDark ? ColorTranslator.FromHtml("#2D3138") : p.CardBg;
        Color neutralBorder = p.IsDark ? ColorTranslator.FromHtml("#434955") : ColorTranslator.FromHtml("#D4DCE7");

        switch (tone)
        {
            case FluentToastTone.Success:
                semanticColor = p.Success;
                badgeFill = p.SuccessBg;
                cardBorder = neutralBorder;
                break;

            case FluentToastTone.Warning:
                semanticColor = p.Warn;
                badgeFill = p.WarnBg;
                cardBorder = p.WarnBorder;
                break;

            case FluentToastTone.Error:
                semanticColor = p.Error;
                badgeFill = p.ErrorBg;
                cardBorder = p.ErrorBorder;
                break;

            default:
                semanticColor = p.Accent;
                badgeFill = p.AccentSoft;
                cardBorder = neutralBorder;
                break;
        }
    }

    private void PushLayeredWindow()
    {
        if (IsDisposed || !IsHandleCreated || _renderedBitmap == null)
        {
            return;
        }

        if (!IsOwnerUsable())
        {
            HideImmediately();
            return;
        }

        float s = _dpiScale;
        int cardW = (int)Math.Round(_cardRect.Width);
        int cardH = (int)Math.Round(_cardRect.Height);

        int slideOffsetY = 0;
        if (_phase == ToastPhase.FadeIn)
        {
            slideOffsetY = (int)Math.Round((1f - _alpha) * 6f * s);
        }

        Rectangle workingArea;
        int cardScreenX;
        int cardScreenY;
        if (_owner != null)
        {
            Control anchor = GetAnchorControl();
            Rectangle anchorScreen = anchor.RectangleToScreen(anchor.ClientRectangle);
            workingArea = Screen.FromControl(_owner).WorkingArea;
            cardScreenX = anchorScreen.Left + ((anchorScreen.Width - cardW) / 2);
            cardScreenY = anchorScreen.Bottom - cardH - S(16, s) + slideOffsetY;
        }
        else
        {
            workingArea = (Screen.PrimaryScreen ?? Screen.AllScreens[0]).WorkingArea;
            cardScreenX = workingArea.Right - cardW - S(16, s);
            cardScreenY = workingArea.Bottom - cardH - S(16, s) + slideOffsetY;
        }

        int edgeMargin = S(8, s);
        int maxX = Math.Max(workingArea.Left + edgeMargin, workingArea.Right - cardW - edgeMargin);
        int maxY = Math.Max(workingArea.Top + edgeMargin, workingArea.Bottom - cardH - edgeMargin);
        cardScreenX = Math.Clamp(cardScreenX, workingArea.Left + edgeMargin, maxX);
        cardScreenY = Math.Clamp(cardScreenY, workingArea.Top + edgeMargin, maxY);

        int windowX = cardScreenX - _shadowPadding.Left;
        int windowY = cardScreenY - _shadowPadding.Top;

        IntPtr screenDc = IntPtr.Zero;
        IntPtr memDc = IntPtr.Zero;
        IntPtr hBitmap = IntPtr.Zero;
        IntPtr oldBitmap = IntPtr.Zero;

        try
        {
            screenDc = NativeMethods.GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero)
            {
                return;
            }

            memDc = NativeMethods.CreateCompatibleDC(screenDc);
            if (memDc == IntPtr.Zero)
            {
                return;
            }

            hBitmap = _renderedBitmap.GetHbitmap(Color.FromArgb(0));
            oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

            var size = new NativeMethods.SIZE(_renderedBitmap.Width, _renderedBitmap.Height);
            var pointSource = new NativeMethods.POINT(0, 0);
            var topPos = new NativeMethods.POINT(windowX, windowY);
            byte alphaByte = (byte)Math.Clamp((int)Math.Round(_alpha * 255f), 0, 255);
            var blend = new NativeMethods.BLENDFUNCTION
            {
                BlendOp = NativeMethods.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = alphaByte,
                AlphaFormat = NativeMethods.AC_SRC_ALPHA,
            };

            _ = NativeMethods.UpdateLayeredWindow(
                Handle,
                screenDc,
                ref topPos,
                ref size,
                memDc,
                ref pointSource,
                0,
                ref blend,
                NativeMethods.ULW_ALPHA);
        }
        finally
        {
            if (oldBitmap != IntPtr.Zero && memDc != IntPtr.Zero)
            {
                _ = NativeMethods.SelectObject(memDc, oldBitmap);
            }

            if (hBitmap != IntPtr.Zero)
            {
                _ = NativeMethods.DeleteObject(hBitmap);
            }

            if (memDc != IntPtr.Zero)
            {
                _ = NativeMethods.DeleteDC(memDc);
            }

            if (screenDc != IntPtr.Zero)
            {
                _ = NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }

    private void DisposeRenderedBitmap()
    {
        if (_renderedBitmap != null)
        {
            _renderedBitmap.Dispose();
            _renderedBitmap = null;
        }
    }

    private static float EaseOutCubic(float t)
    {
        float inv = 1f - t;
        return 1f - (inv * inv * inv);
    }

    private static class NativeMethods
    {
        internal const byte AC_SRC_OVER = 0x00;
        internal const byte AC_SRC_ALPHA = 0x01;
        internal const int ULW_ALPHA = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINT
        {
            internal int X;
            internal int Y;

            internal POINT(int x, int y)
            {
                X = x;
                Y = y;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SIZE
        {
            internal int Width;
            internal int Height;

            internal SIZE(int width, int height)
            {
                Width = width;
                Height = height;
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct BLENDFUNCTION
        {
            internal byte BlendOp;
            internal byte BlendFlags;
            internal byte SourceConstantAlpha;
            internal byte AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            int crKey,
            ref BLENDFUNCTION pblend,
            int dwFlags);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DeleteObject(IntPtr hObject);
    }
}
