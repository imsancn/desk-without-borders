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

internal class FluentToggleSwitch : Control, IThemeAware
{
    private ThemePalette _palette = ThemeManager.Current;
    private bool _checked;
    private string _optionLabel = string.Empty;
    private string _onText = string.Empty;
    private string _offText = string.Empty;
    private bool _hovered;
    private bool _pressed;

    internal FluentToggleSwitch()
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
        Size = new Size(44, 24);
        TabStop = true;
        ApplyTheme(_palette);
    }

    internal event EventHandler CheckedChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Checked
    {
        get => _checked;
        set
        {
            if (_checked != value)
            {
                _checked = value;
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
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
    internal string OnText
    {
        get => _onText;
        set
        {
            _onText = value ?? string.Empty;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string OffText
    {
        get => _offText;
        set
        {
            _offText = value ?? string.Empty;
            Invalidate();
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
            if (Enabled && ClientRectangle.Contains(e.Location))
            {
                Checked = !Checked;
            }
            else
            {
                Invalidate();
            }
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
            if (wasPressed)
            {
                Checked = !Checked;
            }
            else
            {
                Invalidate();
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

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        if (!Enabled)
        {
            _hovered = false;
            _pressed = false;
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
        float trackW = 40f * s;
        float trackH = 22f * s;
        string stateText = _checked ? _onText : _offText;
        bool hasStateText = !string.IsNullOrEmpty(_onText) || !string.IsNullOrEmpty(_offText);

        float trackX = hasStateText ? 2f * s : Math.Max(0f, (Width - trackW) / 2f);
        float trackY = (Height - trackH) / 2f;
        var trackRect = new RectangleF(trackX, trackY, trackW, trackH);

        Color trackFill;
        Color trackBorder;
        Color thumbFill;
        Color textColor;

        if (!Enabled)
        {
            trackFill = _checked ? p.DisabledBg : Color.Transparent;
            trackBorder = p.DisabledText;
            thumbFill = p.DisabledText;
            textColor = p.DisabledText;
        }
        else if (_checked)
        {
            trackFill = _pressed ? p.AccentHover : (_hovered ? p.AccentHover : p.Accent);
            trackBorder = Color.Transparent;
            thumbFill = p.AccentFore;
            textColor = p.Text;
        }
        else
        {
            trackFill = _pressed ? p.PressedBg : (_hovered ? p.HoverBg : p.InputBg);
            trackBorder = _hovered || _pressed ? p.Text : p.MutedText;
            thumbFill = _hovered || _pressed ? p.Text : p.MutedText;
            textColor = p.MutedText;
        }

        SmoothingMode prev = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            float radius = trackH / 2f;
            using GraphicsPath trackPath = FluentGraphics.CreateRoundedRect(trackRect, radius);
            if (trackFill.A > 0)
            {
                using var fillBrush = new SolidBrush(trackFill);
                e.Graphics.FillPath(fillBrush, trackPath);
            }

            if (trackBorder.A > 0)
            {
                using var borderPen = new Pen(trackBorder, Math.Max(1f, 1.25f * s));
                e.Graphics.DrawPath(borderPen, trackPath);
            }

            float thumbDiameter = _pressed ? 14.5f * s : (_hovered ? 14f * s : 12.5f * s);
            float pad = (trackH - thumbDiameter) / 2f;
            float thumbX = _checked ? trackRect.Right - pad - thumbDiameter : trackRect.Left + pad;
            float thumbY = trackRect.Top + pad;

            using (var thumbBrush = new SolidBrush(thumbFill))
            {
                e.Graphics.FillEllipse(thumbBrush, thumbX, thumbY, thumbDiameter, thumbDiameter);
            }

            if (Focused && Enabled && ShowFocusCues)
            {
                var focusRect = RectangleF.Inflate(trackRect, 2f * s, 2f * s);
                using GraphicsPath focusPath = FluentGraphics.CreateRoundedRect(focusRect, (trackH + 4f * s) / 2f);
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

        if (hasStateText && !string.IsNullOrEmpty(stateText))
        {
            int textX = (int)Math.Ceiling(trackRect.Right + (8f * s));
            var textRect = new Rectangle(textX, 0, Math.Max(0, Width - textX), Height);
            if (textRect.Width > 0)
            {
                TextRenderer.DrawText(
                    e.Graphics,
                    stateText,
                    Font,
                    textRect,
                    textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
