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

internal class FluentSegmentedControl : Control, IThemeAware
{
    private ThemePalette _palette = ThemeManager.Current;
    private string[] _items = Array.Empty<string>();
    private int _selectedIndex;
    private int _hoveredIndex = -1;
    private string _optionLabel = string.Empty;
    private float _cornerRadius = 7f;
    private bool _useCardActiveStyle;

    internal FluentSegmentedControl()
    {
        SetStyle(
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
        DoubleBuffered = true;
        ResizeRedraw = true;
        Cursor = Cursors.Hand;
        Font = ThemePalette.CreateUiFont(9f);
        Size = new Size(240, 32);
        TabStop = true;
        ApplyTheme(_palette);
    }

    internal event EventHandler SelectedIndexChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string[] Items
    {
        get => _items;
        set
        {
            _items = value ?? Array.Empty<string>();
            if (_items.Length == 0)
            {
                _selectedIndex = -1;
            }
            else if (_selectedIndex < 0 || _selectedIndex >= _items.Length)
            {
                _selectedIndex = 0;
            }

            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int clamped = _items.Length == 0 ? -1 : Math.Clamp(value, 0, _items.Length - 1);
            if (_selectedIndex != clamped)
            {
                _selectedIndex = clamped;
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string SelectedText
    {
        get
        {
            if (_selectedIndex >= 0 && _selectedIndex < _items.Length)
            {
                return _items[_selectedIndex] ?? string.Empty;
            }

            return string.Empty;
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string OptionLabel
    {
        get => _optionLabel;
        set
        {
            _optionLabel = value ?? string.Empty;
            AccessibleName = _optionLabel;
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float CornerRadius
    {
        get => _cornerRadius;
        set
        {
            if (_cornerRadius != value)
            {
                _cornerRadius = value;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool UseCardActiveStyle
    {
        get => _useCardActiveStyle;
        set
        {
            if (_useCardActiveStyle != value)
            {
                _useCardActiveStyle = value;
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

    protected override bool IsInputKey(Keys keyData)
    {
        if (keyData == Keys.Left || keyData == Keys.Right)
        {
            return true;
        }

        return base.IsInputKey(keyData);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = HitTestSegment(e.Location);
        if (idx != _hoveredIndex)
        {
            _hoveredIndex = idx;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredIndex != -1)
        {
            _hoveredIndex = -1;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Enabled)
        {
            Focus();
            int idx = HitTestSegment(e.Location);
            if (idx >= 0)
            {
                SelectedIndex = idx;
            }
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled || _items.Length == 0)
        {
            return;
        }

        if (e.KeyCode == Keys.Left)
        {
            SelectedIndex = Math.Max(0, _selectedIndex - 1);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Right)
        {
            SelectedIndex = Math.Min(_items.Length - 1, _selectedIndex + 1);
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
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        if (!Enabled)
        {
            _hoveredIndex = -1;
        }

        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        Color parentBg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : p.WindowBg;
        e.Graphics.Clear(parentBg);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        float s = DeviceDpi / 96f;
        float penWidth = Math.Max(1f, s);
        float inset = penWidth / 2f;
        var outerRect = new RectangleF(inset, inset, Width - 1f - (inset * 2f), Height - 1f - (inset * 2f));
        if (outerRect.Width <= 0f || outerRect.Height <= 0f)
        {
            return;
        }

        SmoothingMode prev = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            using (GraphicsPath outerPath = FluentGraphics.CreateRoundedRect(outerRect, _cornerRadius * s))
            using (var trackBrush = new SolidBrush(Enabled ? p.CardSubBg : p.DisabledBg))
            using (var borderPen = new Pen(p.Border, penWidth))
            {
                e.Graphics.FillPath(trackBrush, outerPath);
                e.Graphics.DrawPath(borderPen, outerPath);
            }

            if (_items.Length == 0)
            {
                return;
            }

            float pad = 3f * s;
            float innerW = Math.Max(0f, outerRect.Width - (pad * 2f));
            float innerH = Math.Max(0f, outerRect.Height - (pad * 2f));
            float segW = innerW / _items.Length;
            float pillRadius = Math.Max(2f, (_cornerRadius - 2f) * s);

            using var activeFont = new Font(Font, FontStyle.Bold);

            for (int i = 0; i < _items.Length; i++)
            {
                var segRect = new RectangleF(outerRect.X + pad + (i * segW), outerRect.Y + pad, segW, innerH);
                bool isSelected = i == _selectedIndex;
                bool isHovered = i == _hoveredIndex && Enabled;

                if (isSelected)
                {
                    Color pillFill = Enabled
                        ? (_useCardActiveStyle ? p.CardBg : p.Accent)
                        : p.HoverBg;

                    using GraphicsPath pillPath = FluentGraphics.CreateRoundedRect(segRect, pillRadius);
                    using var pillBrush = new SolidBrush(pillFill);
                    e.Graphics.FillPath(pillBrush, pillPath);

                    if (_useCardActiveStyle && Enabled)
                    {
                        using var pillBorder = new Pen(p.Border, penWidth);
                        e.Graphics.DrawPath(pillBorder, pillPath);
                    }
                }
                else if (isHovered)
                {
                    using GraphicsPath hoverPath = FluentGraphics.CreateRoundedRect(segRect, pillRadius);
                    using var hoverBrush = new SolidBrush(p.HoverBg);
                    e.Graphics.FillPath(hoverBrush, hoverPath);
                }

                Color textColor;
                if (!Enabled)
                {
                    textColor = p.DisabledText;
                }
                else if (isSelected)
                {
                    textColor = _useCardActiveStyle ? p.Text : p.AccentFore;
                }
                else
                {
                    textColor = isHovered ? p.Text : p.MutedText;
                }

                var textBounds = Rectangle.Round(segRect);
                TextRenderer.DrawText(
                    e.Graphics,
                    _items[i] ?? string.Empty,
                    isSelected ? activeFont : Font,
                    textBounds,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            if (Focused && Enabled && ShowFocusCues)
            {
                var focusRect = RectangleF.Inflate(outerRect, -1f * s, -1f * s);
                using GraphicsPath focusPath = FluentGraphics.CreateRoundedRect(focusRect, _cornerRadius * s);
                using var focusPen = new Pen(p.Accent, penWidth)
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
    }

    private int HitTestSegment(Point location)
    {
        if (_items.Length == 0 || Width <= 0)
        {
            return -1;
        }

        float s = DeviceDpi / 96f;
        float pad = 3f * s;
        float innerW = Width - (pad * 2f);
        if (innerW <= 0f)
        {
            return -1;
        }

        int idx = (int)((location.X - pad) / (innerW / _items.Length));
        return Math.Clamp(idx, 0, _items.Length - 1);
    }
}
