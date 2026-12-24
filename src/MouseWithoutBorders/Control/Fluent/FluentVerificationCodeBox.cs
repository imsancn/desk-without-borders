// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Controls.Fluent;

internal class FluentVerificationCodeBox : FluentCard
{
    private ThemePalette _palette = ThemeManager.Current;
    private string _captionText = string.Empty;
    private string _codeText = string.Empty;
    private Color? _codeColorOverride;
    private string _badgeText = "ECDH P-256 + AES-256-GCM";
    private string _statusText = string.Empty;
    private bool _showBadge = true;

    internal FluentVerificationCodeBox()
    {
        CornerRadius = 10f;
        UseSubSurface = true;
        ShowBorder = true;
        Size = new Size(360, 128);
        ApplyTheme(_palette);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string CaptionText
    {
        get => _captionText;
        set
        {
            string normalized = value ?? string.Empty;
            if (!string.Equals(_captionText, normalized, StringComparison.Ordinal))
            {
                _captionText = normalized;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string CodeText
    {
        get => _codeText;
        set
        {
            string normalized = value ?? string.Empty;
            if (!string.Equals(_codeText, normalized, StringComparison.Ordinal))
            {
                _codeText = normalized;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color? CodeColorOverride
    {
        get => _codeColorOverride;
        set
        {
            if (_codeColorOverride != value)
            {
                _codeColorOverride = value;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string BadgeText
    {
        get => _badgeText;
        set
        {
            string normalized = value ?? string.Empty;
            if (!string.Equals(_badgeText, normalized, StringComparison.Ordinal))
            {
                _badgeText = normalized;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string StatusText
    {
        get => _statusText;
        set
        {
            string normalized = value ?? string.Empty;
            if (!string.Equals(_statusText, normalized, StringComparison.Ordinal))
            {
                _statusText = normalized;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool ShowBadge
    {
        get => _showBadge;
        set
        {
            if (_showBadge != value)
            {
                _showBadge = value;
                Invalidate();
            }
        }
    }

    public override void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        base.ApplyTheme(_palette);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        ThemePalette p = _palette ?? ThemeManager.Current;
        float s = DeviceDpi / 96f;
        int padX = (int)Math.Round(16f * s);
        int contentW = Math.Max(0, Width - (padX * 2));

        using var captionFont = ThemePalette.CreateUiFont(8.5f);
        using var codeFont = ThemePalette.CreateMonoFont(26f, FontStyle.Bold);
        using var badgeFont = ThemePalette.CreateMonoFont(7.75f, FontStyle.Bold);
        using var statusFont = ThemePalette.CreateUiFont(8.5f);

        bool hasCaption = !string.IsNullOrEmpty(_captionText);
        bool hasBadge = _showBadge && !string.IsNullOrEmpty(_badgeText);
        bool hasStatus = !string.IsNullOrEmpty(_statusText);

        int captionH = hasCaption ? TextRenderer.MeasureText(e.Graphics, _captionText, captionFont).Height : 0;
        int codeH = TextRenderer.MeasureText(e.Graphics, string.IsNullOrEmpty(_codeText) ? "0" : _codeText, codeFont).Height;
        int badgeH = hasBadge ? (int)Math.Round(22f * s) : 0;
        int statusH = hasStatus ? TextRenderer.MeasureText(e.Graphics, _statusText, statusFont).Height : 0;
        int gap = (int)Math.Round(6f * s);

        int totalH = codeH;
        if (hasCaption)
        {
            totalH += captionH + gap;
        }

        if (hasBadge)
        {
            totalH += badgeH + gap;
        }

        if (hasStatus)
        {
            totalH += statusH + (int)Math.Round(4f * s);
        }

        int y = Math.Max((int)Math.Round(8f * s), (Height - totalH) / 2);

        if (hasCaption)
        {
            var captionRect = new Rectangle(padX, y, contentW, captionH);
            TextRenderer.DrawText(
                e.Graphics,
                _captionText,
                captionFont,
                captionRect,
                p.MutedText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            y += captionH + gap;
        }

        var codeRect = new Rectangle(padX, y, contentW, codeH);
        Color codeColor = _codeColorOverride ?? p.Accent;
        TextRenderer.DrawText(
            e.Graphics,
            _codeText,
            codeFont,
            codeRect,
            codeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        y += codeH + gap;

        if (hasBadge)
        {
            Size badgeTextSize = TextRenderer.MeasureText(e.Graphics, _badgeText, badgeFont, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int iconSize = (int)Math.Round(12f * s);
            int badgePadX = (int)Math.Round(9f * s);
            int badgeW = Math.Min(contentW, badgeTextSize.Width + iconSize + (badgePadX * 2) + (int)Math.Round(4f * s));
            float badgeX = (Width - badgeW) / 2f;
            var badgeRect = new RectangleF(badgeX, y, badgeW, badgeH);

            SmoothingMode prev = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using GraphicsPath path = FluentGraphics.CreateRoundedRect(badgeRect, badgeH / 2f);
                using (var bgBrush = new SolidBrush(p.SuccessBg))
                {
                    e.Graphics.FillPath(bgBrush, path);
                }

                var shieldRect = new RectangleF(badgeRect.X + badgePadX, badgeRect.Y + ((badgeH - iconSize) / 2f), iconSize, iconSize);
                FluentGraphics.DrawShieldIcon(e.Graphics, shieldRect, p.Success);
            }
            finally
            {
                e.Graphics.SmoothingMode = prev;
            }

            int badgeTextX = (int)Math.Round(badgeRect.X + badgePadX + iconSize + (3f * s));
            var badgeTextRect = new Rectangle(badgeTextX, y, Math.Max(0, (int)Math.Round(badgeRect.Right) - badgeTextX - badgePadX), badgeH);
            TextRenderer.DrawText(
                e.Graphics,
                _badgeText,
                badgeFont,
                badgeTextRect,
                p.Success,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            y += badgeH + (int)Math.Round(4f * s);
        }

        if (hasStatus)
        {
            var statusRect = new Rectangle(padX, y, contentW, statusH);
            TextRenderer.DrawText(
                e.Graphics,
                _statusText,
                statusFont,
                statusRect,
                p.MutedText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
