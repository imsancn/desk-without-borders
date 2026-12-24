// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Controls.Fluent;

internal class FluentCard : Panel, IThemeAware
{
    private ThemePalette _palette = ThemeManager.Current;
    private float _cornerRadius = 10f;
    private bool _useSubSurface;
    private bool _dashedBorder;
    private bool _showBorder = true;
    private Color? _customBackColor;
    private Color? _customBorderColor;
    private float _borderThickness = 1f;

    internal FluentCard()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        ApplyTheme(_palette);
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
    internal bool UseSubSurface
    {
        get => _useSubSurface;
        set
        {
            if (_useSubSurface != value)
            {
                _useSubSurface = value;
                SyncBackColor();
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool DashedBorder
    {
        get => _dashedBorder;
        set
        {
            if (_dashedBorder != value)
            {
                _dashedBorder = value;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool ShowBorder
    {
        get => _showBorder;
        set
        {
            if (_showBorder != value)
            {
                _showBorder = value;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color? CustomBackColor
    {
        get => _customBackColor;
        set
        {
            if (_customBackColor != value)
            {
                _customBackColor = value;
                SyncBackColor();
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Color? CustomBorderColor
    {
        get => _customBorderColor;
        set
        {
            if (_customBorderColor != value)
            {
                _customBorderColor = value;
                Invalidate();
            }
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal float BorderThickness
    {
        get => _borderThickness;
        set
        {
            if (_borderThickness != value)
            {
                _borderThickness = value;
                Invalidate();
            }
        }
    }

    public virtual void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        SyncBackColor();
        ForeColor = _palette.Text;
        Invalidate();
    }

    protected override void OnParentBackColorChanged(System.EventArgs e)
    {
        base.OnParentBackColorChanged(e);
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        Color outside = ResolveParentBackColor(p);
        e.Graphics.Clear(outside);

        float s = DeviceDpi / 96f;
        float penWidth = _borderThickness * s;
        float inset = _showBorder ? (penWidth / 2f) : 0f;
        var rect = new RectangleF(inset, inset, Width - 1f - (inset * 2f), Height - 1f - (inset * 2f));
        if (rect.Width <= 0f || rect.Height <= 0f)
        {
            return;
        }

        Color fill = ResolveFillColor(p);
        Color border = _customBorderColor ?? p.Border;

        SmoothingMode prev = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            using GraphicsPath path = FluentGraphics.CreateRoundedRect(rect, _cornerRadius * s);
            using (var brush = new SolidBrush(fill))
            {
                e.Graphics.FillPath(brush, path);
            }

            if (_showBorder && border.A > 0)
            {
                using var pen = new Pen(border, penWidth);
                if (_dashedBorder)
                {
                    pen.DashStyle = DashStyle.Custom;
                    pen.DashPattern = new[] { 4f, 3f };
                }

                e.Graphics.DrawPath(pen, path);
            }
        }
        finally
        {
            e.Graphics.SmoothingMode = prev;
        }
    }

    private void SyncBackColor()
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        Color fill = ResolveFillColor(p);
        if (BackColor != fill)
        {
            BackColor = fill;
        }
    }

    private Color ResolveFillColor(ThemePalette p)
    {
        if (_customBackColor.HasValue)
        {
            return _customBackColor.Value;
        }

        return _useSubSurface ? p.CardSubBg : p.CardBg;
    }

    private Color ResolveParentBackColor(ThemePalette p)
    {
        if (Parent != null && Parent.BackColor.A == 255)
        {
            return Parent.BackColor;
        }

        return p.WindowBg;
    }
}
