// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Controls.Fluent;

internal class FluentToolStripRenderer : ToolStripProfessionalRenderer, IThemeAware
{
    private readonly FluentColorTable _colors;
    private ThemePalette _palette;

    internal FluentToolStripRenderer()
        : this(ThemeManager.Current)
    {
    }

    internal FluentToolStripRenderer(ThemePalette palette)
        : this(new FluentColorTable(palette ?? ThemeManager.Current), palette ?? ThemeManager.Current)
    {
    }

    private FluentToolStripRenderer(FluentColorTable colors, ThemePalette palette)
        : base(colors)
    {
        _colors = colors;
        _palette = palette;
        RoundedEdges = true;
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        _colors.UpdatePalette(_palette);
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        using var brush = new SolidBrush(p.CardBg);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        var rect = new Rectangle(0, 0, Math.Max(0, e.ToolStrip.Width - 1), Math.Max(0, e.ToolStrip.Height - 1));
        using var pen = new Pen(p.Border, 1f);
        e.Graphics.DrawRectangle(pen, rect);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        using var brush = new SolidBrush(p.CardBg);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Enabled || !e.Item.Selected)
        {
            return;
        }

        ThemePalette p = _palette ?? ThemeManager.Current;
        float s = e.ToolStrip.DeviceDpi / 96f;
        var rect = new RectangleF(4f * s, 1f * s, Math.Max(0f, e.Item.Width - (8f * s)), Math.Max(0f, e.Item.Height - (2f * s)));

        SmoothingMode prev = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            using GraphicsPath path = FluentGraphics.CreateRoundedRect(rect, 5f * s);
            using var brush = new SolidBrush(p.HoverBg);
            e.Graphics.FillPath(brush, path);
        }
        finally
        {
            e.Graphics.SmoothingMode = prev;
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        e.TextColor = e.Item.Enabled ? p.Text : p.DisabledText;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        float s = e.ToolStrip.DeviceDpi / 96f;
        Rectangle bounds = e.ImageRectangle;
        var pillRect = new RectangleF(bounds.X - (1f * s), bounds.Y - (1f * s), bounds.Width + (2f * s), bounds.Height + (2f * s));

        SmoothingMode prev = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            using (GraphicsPath path = FluentGraphics.CreateRoundedRect(pillRect, 4f * s))
            using (var fill = new SolidBrush(p.AccentSoft))
            {
                e.Graphics.FillPath(fill, path);
            }

            float cx = pillRect.X + (pillRect.Width / 2f);
            float cy = pillRect.Y + (pillRect.Height / 2f);
            using var pen = new Pen(p.Accent, Math.Max(1.5f, 1.7f * s))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round,
            };
            e.Graphics.DrawLines(pen, new[]
            {
                new PointF(cx - (3.5f * s), cy + (0.2f * s)),
                new PointF(cx - (0.8f * s), cy + (3.0f * s)),
                new PointF(cx + (3.8f * s), cy - (2.8f * s)),
            });
        }
        finally
        {
            e.Graphics.SmoothingMode = prev;
        }
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        float s = e.ToolStrip.DeviceDpi / 96f;
        int y = e.Item.Height / 2;
        int margin = (int)Math.Round(10f * s);
        using var pen = new Pen(p.Separator, 1f);
        e.Graphics.DrawLine(pen, margin, y, Math.Max(margin, e.Item.Width - margin), y);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        e.ArrowColor = e.Item.Enabled ? p.MutedText : p.DisabledText;
        base.OnRenderArrow(e);
    }

    private sealed class FluentColorTable : ProfessionalColorTable
    {
        private ThemePalette _palette;

        internal FluentColorTable(ThemePalette palette)
        {
            _palette = palette;
            UseSystemColors = false;
        }

        public override Color ToolStripDropDownBackground => _palette.CardBg;

        public override Color MenuBorder => _palette.Border;

        public override Color MenuItemBorder => Color.Transparent;

        public override Color MenuItemSelected => _palette.HoverBg;

        public override Color MenuItemSelectedGradientBegin => _palette.HoverBg;

        public override Color MenuItemSelectedGradientEnd => _palette.HoverBg;

        public override Color MenuItemPressedGradientBegin => _palette.PressedBg;

        public override Color MenuItemPressedGradientMiddle => _palette.PressedBg;

        public override Color MenuItemPressedGradientEnd => _palette.PressedBg;

        public override Color ImageMarginGradientBegin => _palette.CardBg;

        public override Color ImageMarginGradientMiddle => _palette.CardBg;

        public override Color ImageMarginGradientEnd => _palette.CardBg;

        public override Color SeparatorDark => _palette.Separator;

        public override Color SeparatorLight => _palette.Separator;

        public override Color CheckBackground => _palette.AccentSoft;

        public override Color CheckSelectedBackground => _palette.AccentSoft;

        public override Color CheckPressedBackground => _palette.AccentSoft;

        internal void UpdatePalette(ThemePalette palette)
        {
            _palette = palette ?? ThemeManager.Current;
        }
    }
}
