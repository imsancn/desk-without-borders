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

internal class FluentNavButton : Control, IThemeAware
{
    private ThemePalette _palette = ThemeManager.Current;
    private bool _selected;
    private string _glyphText = string.Empty;
    private string _labelText = string.Empty;
    private bool _hovered;
    private bool _pressed;

    internal FluentNavButton()
    {
        SetStyle(
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable |
            ControlStyles.StandardClick,
            true);
        DoubleBuffered = true;
        ResizeRedraw = true;
        Cursor = Cursors.Hand;
        Font = ThemePalette.CreateUiFont(9.5f);
        Size = new Size(176, 38);
        TabStop = true;
        ApplyTheme(_palette);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Selected
    {
        get => _selected;
        set
        {
            if (_selected != value)
            {
                _selected = value;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string GlyphText
    {
        get => _glyphText;
        set
        {
            string normalized = value ?? string.Empty;
            if (!string.Equals(_glyphText, normalized, StringComparison.Ordinal))
            {
                _glyphText = normalized;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string LabelText
    {
        get => _labelText;
        set
        {
            string normalized = value ?? string.Empty;
            if (!string.Equals(_labelText, normalized, StringComparison.Ordinal))
            {
                _labelText = normalized;
                AccessibleName = _labelText;
                Invalidate();
            }
        }
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        ForeColor = _palette.Text;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Enabled)
        {
            _pressed = true;
            Focus();
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_pressed)
        {
            _pressed = false;
            Invalidate();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
        {
            _pressed = true;
            Invalidate();
            e.Handled = true;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
        {
            bool wasPressed = _pressed;
            _pressed = false;
            Invalidate();
            if (wasPressed)
            {
                OnClick(EventArgs.Empty);
            }

            e.Handled = true;
        }
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        _pressed = false;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        Color parentBg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : p.SidebarBg;
        e.Graphics.Clear(parentBg);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        float s = DeviceDpi / 96f;
        var rect = new RectangleF(1f, 1f, Math.Max(0f, Width - 2f), Math.Max(0f, Height - 2f));
        if (rect.Width <= 0f || rect.Height <= 0f)
        {
            return;
        }

        Color fill = Color.Transparent;
        if (_selected)
        {
            fill = p.CardBg;
        }
        else if (_pressed && Enabled)
        {
            fill = p.PressedBg;
        }
        else if (_hovered && Enabled)
        {
            fill = p.HoverBg;
        }

        SmoothingMode prev = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            if (fill.A > 0)
            {
                using GraphicsPath path = FluentGraphics.CreateRoundedRect(rect, 7f * s);
                using var brush = new SolidBrush(fill);
                e.Graphics.FillPath(brush, path);
            }

            if (_selected)
            {
                float pillW = 3f * s;
                float pillH = Math.Min(18f * s, rect.Height * 0.52f);
                var indicator = new RectangleF(rect.X + (1.5f * s), rect.Y + ((rect.Height - pillH) / 2f), pillW, pillH);
                using GraphicsPath pillPath = FluentGraphics.CreateRoundedRect(indicator, pillW / 2f);
                using var accentBrush = new SolidBrush(p.Accent);
                e.Graphics.FillPath(accentBrush, pillPath);
            }

            if (Focused && Enabled && ShowFocusCues)
            {
                var focusRect = RectangleF.Inflate(rect, -2f * s, -2f * s);
                using GraphicsPath focusPath = FluentGraphics.CreateRoundedRect(focusRect, 5f * s);
                using var focusPen = new Pen(p.Accent, Math.Max(1f, s))
                {
                    DashStyle = DashStyle.Dot,
                };
                e.Graphics.DrawPath(focusPen, focusPath);
            }
        }
        finally
        {
            e.Graphics.SmoothingMode = prev;
        }

        Color textColor = !Enabled ? p.DisabledText : (_selected ? p.Text : (_hovered ? p.Text : p.MutedText));
        Color glyphColor = !Enabled ? p.DisabledText : (_selected ? p.Accent : (_hovered ? p.Text : p.MutedText));

        int leftPad = (int)Math.Round(13f * s);
        int textX = leftPad;

        if (!string.IsNullOrEmpty(_glyphText))
        {
            int glyphW = (int)Math.Round(22f * s);
            var glyphBounds = new Rectangle(leftPad, 0, glyphW, Height);
            TextRenderer.DrawText(
                e.Graphics,
                _glyphText,
                Font,
                glyphBounds,
                glyphColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            textX += glyphW + (int)Math.Round(6f * s);
        }

        string label = !string.IsNullOrEmpty(_labelText) ? _labelText : (Text ?? string.Empty);
        var labelBounds = new Rectangle(textX, 0, Math.Max(0, Width - textX - (int)Math.Round(10f * s)), Height);

        if (_selected)
        {
            using var boldFont = new Font(Font, FontStyle.Bold);
            TextRenderer.DrawText(
                e.Graphics,
                label,
                boldFont,
                labelBounds,
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        else
        {
            TextRenderer.DrawText(
                e.Graphics,
                label,
                Font,
                labelBounds,
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
