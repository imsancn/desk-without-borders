// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Controls.Fluent;

internal sealed class FluentToolTip : ToolTip
{
    private const TextFormatFlags MeasureFlags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
    private const TextFormatFlags DrawFlags = TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter | TextFormatFlags.TextBoxControl;

    private Font _cachedFont;
    private int _cachedDpi;

    internal FluentToolTip()
    {
        Initialize();
    }

    internal FluentToolTip(IContainer container)
        : base(container)
    {
        Initialize();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Popup -= OnPopup;
            Draw -= OnDraw;
            _cachedFont?.Dispose();
            _cachedFont = null;
        }

        base.Dispose(disposing);
    }

    private void Initialize()
    {
        OwnerDraw = true;
        Popup += OnPopup;
        Draw += OnDraw;
    }

    private void OnPopup(object sender, PopupEventArgs e)
    {
        string text = e.AssociatedControl != null ? GetToolTip(e.AssociatedControl) : string.Empty;
        if (string.IsNullOrEmpty(text))
        {
            e.ToolTipSize = Size.Empty;
            return;
        }

        int dpi = e.AssociatedControl?.DeviceDpi > 0 ? e.AssociatedControl.DeviceDpi : 96;
        float s = dpi / 96f;
        Font font = GetFontForDpi(dpi);

        int maxTextWidth = (int)Math.Round(320f * s);
        int padH = (int)Math.Round(10f * s);
        int padV = (int)Math.Round(7f * s);

        Size textSize = TextRenderer.MeasureText(text, font, new Size(maxTextWidth, 0), MeasureFlags);
        e.ToolTipSize = new Size(
            textSize.Width + (padH * 2) + 2,
            textSize.Height + (padV * 2) + 2);
    }

    private void OnDraw(object sender, DrawToolTipEventArgs e)
    {
        ThemePalette p = ThemeManager.Current;
        Color bg = p.IsDark ? ColorTranslator.FromHtml("#2D3138") : p.CardBg;
        Color border = p.IsDark ? ColorTranslator.FromHtml("#434955") : p.Border;

        int dpi = e.AssociatedControl?.DeviceDpi > 0 ? e.AssociatedControl.DeviceDpi : 96;
        float s = dpi / 96f;
        int padH = (int)Math.Round(10f * s);
        int padV = (int)Math.Round(7f * s);
        Font font = GetFontForDpi(dpi);

        using (var bgBrush = new SolidBrush(bg))
        {
            e.Graphics.FillRectangle(bgBrush, e.Bounds);
        }

        using (var borderPen = new Pen(border, 1f))
        {
            e.Graphics.DrawRectangle(
                borderPen,
                e.Bounds.X,
                e.Bounds.Y,
                Math.Max(0, e.Bounds.Width - 1),
                Math.Max(0, e.Bounds.Height - 1));
        }

        var textRect = new Rectangle(
            e.Bounds.X + padH + 1,
            e.Bounds.Y + padV + 1,
            Math.Max(0, e.Bounds.Width - ((padH + 1) * 2)),
            Math.Max(0, e.Bounds.Height - ((padV + 1) * 2)));

        TextRenderer.DrawText(e.Graphics, e.ToolTipText, font, textRect, p.Text, DrawFlags);
    }

    private Font GetFontForDpi(int dpi)
    {
        if (_cachedFont == null || _cachedDpi != dpi)
        {
            _cachedFont?.Dispose();
            float fontSizePx = 8.75f * dpi / 72f;
            _cachedFont = new Font("Microsoft YaHei UI", fontSizePx, FontStyle.Regular, GraphicsUnit.Pixel);
            _cachedDpi = dpi;
        }

        return _cachedFont;
    }
}
