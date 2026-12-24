// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Controls.Fluent;

internal class FluentComboBox : ComboBox, IThemeAware
{
    private const int WmPaint = 0x000F;
    private const int WmNcPaint = 0x0085;

    private ThemePalette _palette = ThemeManager.Current;
    private bool _hovered;

    internal FluentComboBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        DoubleBuffered = true;
        Font = ThemePalette.CreateUiFont(9f);
        ItemHeight = 24;
        ApplyTheme(_palette);
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        BackColor = _palette.InputBg;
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
        Invalidate();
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

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        bool isComboEdit = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
        bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        Color bg = !Enabled
            ? p.DisabledBg
            : (isSelected && !isComboEdit ? p.AccentSoft : p.InputBg);
        Color fg = !Enabled
            ? p.DisabledText
            : (isSelected && !isComboEdit ? (p.IsDark ? p.Text : p.Accent) : p.Text);

        using (var brush = new SolidBrush(bg))
        {
            e.Graphics.FillRectangle(brush, e.Bounds);
        }

        if (e.Index >= 0 && e.Index < Items.Count)
        {
            string itemText = GetItemText(Items[e.Index]) ?? string.Empty;
            float s = DeviceDpi / 96f;
            int padX = (int)Math.Round(8f * s);
            var textRect = new Rectangle(e.Bounds.X + padX, e.Bounds.Y, Math.Max(0, e.Bounds.Width - (padX * 2)), e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                itemText,
                Font,
                textRect,
                fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);

        if (m.Msg == WmPaint || m.Msg == WmNcPaint)
        {
            PaintClosedChrome();
        }
    }

    private void PaintClosedChrome()
    {
        if (!IsHandleCreated || Width <= 2 || Height <= 2)
        {
            return;
        }

        ThemePalette p = _palette ?? ThemeManager.Current;
        float s = DeviceDpi / 96f;
        float penWidth = Focused && Enabled ? Math.Max(1.5f, 1.5f * s) : Math.Max(1f, s);
        float inset = penWidth / 2f;
        var rect = new RectangleF(inset, inset, Width - 1f - (inset * 2f), Height - 1f - (inset * 2f));
        Color parentBg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : p.CardBg;
        Color fill = Enabled ? p.InputBg : p.DisabledBg;
        Color border = !Enabled ? p.Border : (Focused || DroppedDown ? p.Accent : (_hovered ? p.MutedText : p.Border));
        Color textColor = Enabled ? p.Text : p.DisabledText;
        Color arrowColor = Enabled ? p.MutedText : p.DisabledText;

        using Graphics g = Graphics.FromHwnd(Handle);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Paint outer corners cleanly over native combo chrome.
        using (var cornerBrush = new SolidBrush(parentBg))
        {
            g.FillRectangle(cornerBrush, 0, 0, Width, Height);
        }

        using (GraphicsPath path = FluentGraphics.CreateRoundedRect(rect, 6f * s))
        using (var fillBrush = new SolidBrush(fill))
        using (var borderPen = new Pen(border, penWidth))
        {
            g.FillPath(fillBrush, path);
            g.DrawPath(borderPen, path);
        }

        int arrowAreaW = (int)Math.Round(26f * s);
        int textPad = (int)Math.Round(10f * s);
        var textBounds = new Rectangle(textPad, 0, Math.Max(0, Width - textPad - arrowAreaW), Height);
        string display = SelectedIndex >= 0 && SelectedIndex < Items.Count
            ? (GetItemText(Items[SelectedIndex]) ?? string.Empty)
            : (Text ?? string.Empty);

        TextRenderer.DrawText(
            g,
            display,
            Font,
            textBounds,
            textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        float cx = Width - (arrowAreaW / 2f) - (1f * s);
        float cy = Height / 2f;
        float halfW = 4f * s;
        float halfH = 2.2f * s;
        using var arrowPen = new Pen(arrowColor, Math.Max(1.3f, 1.4f * s))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        g.DrawLines(arrowPen, new[]
        {
            new PointF(cx - halfW, cy - halfH),
            new PointF(cx, cy + halfH),
            new PointF(cx + halfW, cy - halfH),
        });
    }
}
