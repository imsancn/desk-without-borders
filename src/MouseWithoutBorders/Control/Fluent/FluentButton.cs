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

internal enum FluentButtonVariant
{
    Primary,
    Secondary,
    Success,
    Subtle,
    Danger,
}

internal class FluentButton : Control, IThemeAware, IButtonControl
{
    private ThemePalette _palette = ThemeManager.Current;
    private FluentButtonVariant _variant = FluentButtonVariant.Secondary;
    private float _cornerRadius = 6f;
    private string _glyphText = string.Empty;
    private DialogResult _dialogResult = DialogResult.None;
    private bool _isDefault;
    private bool _hovered;
    private bool _pressed;

    internal FluentButton()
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
        Font = ThemePalette.CreateUiFont(9f);
        Size = new Size(104, 34);
        TabStop = true;
        ApplyTheme(_palette);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DialogResult DialogResult
    {
        get => _dialogResult;
        set
        {
            if (Enum.IsDefined(typeof(DialogResult), value))
            {
                _dialogResult = value;
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal FluentButtonVariant Variant
    {
        get => _variant;
        set
        {
            if (_variant != value)
            {
                _variant = value;
                Invalidate();
            }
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

    public void NotifyDefault(bool value)
    {
        if (_isDefault != value)
        {
            _isDefault = value;
            Invalidate();
        }
    }

    public void PerformClick()
    {
        if (CanSelect)
        {
            OnClick(EventArgs.Empty);
        }
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        ForeColor = _palette.Text;
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        if (!Enabled)
        {
            return;
        }

        System.Windows.Forms.Form form = FindForm();
        if (form != null && _dialogResult != DialogResult.None)
        {
            form.DialogResult = _dialogResult;
        }

        base.OnClick(e);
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
                PerformClick();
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

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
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
        var rect = new RectangleF(inset, inset, Width - 1f - (inset * 2f), Height - 1f - (inset * 2f));
        if (rect.Width <= 0f || rect.Height <= 0f)
        {
            return;
        }

        ResolveColors(p, out Color fill, out Color border, out Color textColor);

        SmoothingMode prev = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            using GraphicsPath path = FluentGraphics.CreateRoundedRect(rect, _cornerRadius * s);
            if (fill.A > 0)
            {
                using var brush = new SolidBrush(fill);
                e.Graphics.FillPath(brush, path);
            }

            if (border.A > 0)
            {
                using var pen = new Pen(border, _isDefault && Enabled && _variant == FluentButtonVariant.Secondary ? penWidth * 1.5f : penWidth);
                e.Graphics.DrawPath(pen, path);
            }

            if (Focused && Enabled && ShowFocusCues)
            {
                var focusRect = RectangleF.Inflate(rect, -2f * s, -2f * s);
                using GraphicsPath focusPath = FluentGraphics.CreateRoundedRect(focusRect, Math.Max(2f, (_cornerRadius - 1.5f) * s));
                using var focusPen = new Pen(_variant == FluentButtonVariant.Primary || _variant == FluentButtonVariant.Success ? textColor : p.Accent, penWidth)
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

        string display = string.IsNullOrEmpty(_glyphText)
            ? (Text ?? string.Empty)
            : (string.IsNullOrEmpty(Text) ? _glyphText : $"{_glyphText}  {Text}");

        var textBounds = new Rectangle(
            (int)Math.Round(8f * s),
            0,
            Math.Max(0, Width - (int)Math.Round(16f * s)),
            Height);

        TextRenderer.DrawText(
            e.Graphics,
            display,
            Font,
            textBounds,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private void ResolveColors(ThemePalette p, out Color fill, out Color border, out Color textColor)
    {
        if (!Enabled)
        {
            fill = _variant == FluentButtonVariant.Subtle ? Color.Transparent : p.DisabledBg;
            border = _variant == FluentButtonVariant.Subtle ? Color.Transparent : p.Border;
            textColor = p.DisabledText;
            return;
        }

        switch (_variant)
        {
            case FluentButtonVariant.Primary:
                fill = _pressed ? DarkenOrLighten(p.AccentHover, p.IsDark ? -14 : -18) : (_hovered ? p.AccentHover : p.Accent);
                border = Color.Transparent;
                textColor = p.AccentFore;
                break;

            case FluentButtonVariant.Success:
                fill = _pressed ? DarkenOrLighten(p.SuccessSolidHover, p.IsDark ? -12 : -16) : (_hovered ? p.SuccessSolidHover : p.SuccessSolid);
                border = Color.Transparent;
                textColor = Color.White;
                break;

            case FluentButtonVariant.Danger:
                fill = _pressed ? DarkenOrLighten(p.ErrorBg, p.IsDark ? 14 : -16) : (_hovered ? p.ErrorBg : p.CardBg);
                border = _hovered || _pressed ? p.Error : p.ErrorBorder;
                textColor = p.Error;
                break;

            case FluentButtonVariant.Subtle:
                fill = _pressed ? p.PressedBg : (_hovered ? p.HoverBg : Color.Transparent);
                border = Color.Transparent;
                textColor = _hovered || _pressed ? p.Text : p.MutedText;
                break;

            default:
                fill = _pressed ? p.PressedBg : (_hovered ? p.HoverBg : p.CardBg);
                border = _isDefault ? p.Accent : p.Border;
                textColor = p.Text;
                break;
        }
    }

    private static Color DarkenOrLighten(Color color, int delta)
    {
        return Color.FromArgb(
            color.A,
            Math.Clamp(color.R + delta, 0, 255),
            Math.Clamp(color.G + delta, 0, 255),
            Math.Clamp(color.B + delta, 0, 255));
    }
}
