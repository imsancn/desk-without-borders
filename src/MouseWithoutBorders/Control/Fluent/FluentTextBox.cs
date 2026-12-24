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

internal class FluentTextBox : UserControl, IThemeAware
{
    private readonly TextBox _inner;
    private ThemePalette _palette = ThemeManager.Current;
    private float _cornerRadius = 6f;
    private bool _hovered;
    private bool _focused;

    internal FluentTextBox()
    {
        SetStyle(
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
        ResizeRedraw = true;
        Size = new Size(200, 32);
        Font = ThemePalette.CreateUiFont(9.5f);

        _inner = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = Font,
            TabStop = true,
        };

        _inner.TextChanged += (_, e) => OnTextChanged(e);
        _inner.KeyDown += (_, e) => OnKeyDown(e);
        _inner.GotFocus += (_, _) =>
        {
            _focused = true;
            Invalidate();
        };
        _inner.LostFocus += (_, _) =>
        {
            _focused = false;
            Invalidate();
        };
        _inner.MouseEnter += (_, _) =>
        {
            _hovered = true;
            Invalidate();
        };
        _inner.MouseLeave += (_, _) =>
        {
            _hovered = false;
            Invalidate();
        };

        _inner.HandleCreated += (_, _) => ApplyScrollBarTheme();
        Controls.Add(_inner);
        ApplyTheme(_palette);
        LayoutInner();
    }

    internal TextBox InnerTextBox => _inner;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public override string Text
    {
        get => _inner.Text;
        set => _inner.Text = value ?? string.Empty;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string PlaceholderText
    {
        get => _inner.PlaceholderText;
        set => _inner.PlaceholderText = value ?? string.Empty;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal char PasswordChar
    {
        get => _inner.PasswordChar;
        set => _inner.PasswordChar = value;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool UseSystemPasswordChar
    {
        get => _inner.UseSystemPasswordChar;
        set => _inner.UseSystemPasswordChar = value;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool ReadOnly
    {
        get => _inner.ReadOnly;
        set
        {
            _inner.ReadOnly = value;
            ApplyTheme(_palette);
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Multiline
    {
        get => _inner.Multiline;
        set
        {
            _inner.Multiline = value;
            LayoutInner();
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal ScrollBars ScrollBars
    {
        get => _inner.ScrollBars;
        set => _inner.ScrollBars = value;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int MaxLength
    {
        get => _inner.MaxLength;
        set => _inner.MaxLength = value;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal HorizontalAlignment TextAlign
    {
        get => _inner.TextAlign;
        set => _inner.TextAlign = value;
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

    public new bool Focus()
    {
        return _inner.Focus();
    }

    internal void SelectAll()
    {
        _inner.SelectAll();
    }

    internal void Clear()
    {
        _inner.Clear();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        Color fill = Enabled ? _palette.InputBg : _palette.DisabledBg;
        Color fore = Enabled ? _palette.Text : _palette.DisabledText;
        BackColor = fill;
        ForeColor = fore;
        _inner.BackColor = fill;
        _inner.ForeColor = fore;
        ApplyScrollBarTheme();
        Invalidate();
    }

    private void ApplyScrollBarTheme()
    {
        if (_inner != null && _inner.IsHandleCreated)
        {
            DwmHelper.ApplyDarkScrollBar(_inner.Handle, _palette.IsDark);
        }
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (_inner != null)
        {
            _inner.Font = Font;
            LayoutInner();
        }
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        _inner.Enabled = Enabled;
        ApplyTheme(_palette);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutInner();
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
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        _inner.Focus();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        Color parentBg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : p.CardBg;
        e.Graphics.Clear(parentBg);

        float s = DeviceDpi / 96f;
        float penWidth = _focused && Enabled ? Math.Max(1.5f, 1.5f * s) : Math.Max(1f, s);
        float inset = penWidth / 2f;
        var rect = new RectangleF(inset, inset, Width - 1f - (inset * 2f), Height - 1f - (inset * 2f));
        if (rect.Width <= 0f || rect.Height <= 0f)
        {
            return;
        }

        Color fill = Enabled ? p.InputBg : p.DisabledBg;
        Color border = !Enabled ? p.Border : (_focused ? p.Accent : (_hovered ? p.MutedText : p.Border));

        SmoothingMode prev = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            using GraphicsPath path = FluentGraphics.CreateRoundedRect(rect, _cornerRadius * s);
            using (var fillBrush = new SolidBrush(fill))
            {
                e.Graphics.FillPath(fillBrush, path);
            }

            using var borderPen = new Pen(border, penWidth);
            e.Graphics.DrawPath(borderPen, path);
        }
        finally
        {
            e.Graphics.SmoothingMode = prev;
        }
    }

    private void LayoutInner()
    {
        if (_inner == null)
        {
            return;
        }

        float s = DeviceDpi / 96f;
        int padX = (int)Math.Round(10f * s);
        int padY = (int)Math.Round(6f * s);

        if (_inner.Multiline)
        {
            _inner.Location = new Point(padX, padY);
            _inner.Size = new Size(Math.Max(0, Width - (padX * 2)), Math.Max(0, Height - (padY * 2)));
        }
        else
        {
            int innerHeight = _inner.PreferredHeight;
            int y = Math.Max(1, (Height - innerHeight) / 2);
            _inner.Location = new Point(padX, y);
            _inner.Width = Math.Max(0, Width - (padX * 2));
        }
    }
}
