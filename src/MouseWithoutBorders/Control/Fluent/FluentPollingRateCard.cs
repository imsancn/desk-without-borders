// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Controls.Fluent;

internal sealed class FluentPollingRateCard : Control, IThemeAware
{
    private static readonly Color DarkAccent = ColorTranslator.FromHtml("#FF6B2B");
    private static readonly Color DarkHoverFill = ColorTranslator.FromHtml("#36231C");
    private static readonly Color DarkPressedFill = ColorTranslator.FromHtml("#462A20");
    private static readonly Color DarkNeutralDot = ColorTranslator.FromHtml("#B4BCC8");

    private static readonly Color LightAccent = ColorTranslator.FromHtml("#D94E14");
    private static readonly Color LightHoverFill = ColorTranslator.FromHtml("#FCECE4");
    private static readonly Color LightPressedFill = ColorTranslator.FromHtml("#F7DCD0");
    private static readonly Color LightNeutralDot = ColorTranslator.FromHtml("#7B8797");

    private ThemePalette _palette = ThemeManager.Current;
    private PollingRateSnapshot _snapshot = PollingRateSnapshot.Empty;
    private RectangleF _actionRect;
    private bool _actionHovered;
    private bool _actionPressed;

    internal event EventHandler ToggleRequested;

    internal FluentPollingRateCard()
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
        TabStop = true;
        Size = new Size(560, 264);
    }

    internal static Color GetAccentColor(ThemePalette palette) =>
        (palette ?? ThemeManager.Current).IsDark ? DarkAccent : LightAccent;

    internal void SetSnapshot(PollingRateSnapshot snapshot)
    {
        _snapshot = snapshot ?? PollingRateSnapshot.Empty;
        Invalidate();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool hit = _actionRect.Contains(e.Location);
        if (hit != _actionHovered)
        {
            _actionHovered = hit;
            Cursor = hit ? Cursors.Hand : Cursors.Default;
            Invalidate(Rectangle.Ceiling(RectangleF.Inflate(_actionRect, 4, 4)));
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_actionHovered || _actionPressed)
        {
            _actionHovered = false;
            _actionPressed = false;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && _actionRect.Contains(e.Location))
        {
            _actionPressed = true;
            Focus();
            Invalidate(Rectangle.Ceiling(RectangleF.Inflate(_actionRect, 4, 4)));
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_actionPressed)
        {
            bool trigger = e.Button == MouseButtons.Left && _actionRect.Contains(e.Location);
            _actionPressed = false;
            Invalidate(Rectangle.Ceiling(RectangleF.Inflate(_actionRect, 4, 4)));
            if (trigger)
            {
                ToggleRequested?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
        {
            _actionPressed = true;
            Invalidate(Rectangle.Ceiling(RectangleF.Inflate(_actionRect, 4, 4)));
            e.Handled = true;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
        {
            bool wasPressed = _actionPressed;
            _actionPressed = false;
            Invalidate(Rectangle.Ceiling(RectangleF.Inflate(_actionRect, 4, 4)));
            if (wasPressed)
            {
                ToggleRequested?.Invoke(this, EventArgs.Empty);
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
        _actionPressed = false;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        Color parentBg = p.WindowBg;
        Control cur = Parent;
        while (cur != null)
        {
            if (cur.BackColor.A == 255)
            {
                parentBg = cur.BackColor;
                break;
            }

            cur = cur.Parent;
        }

        e.Graphics.Clear(parentBg);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        PollingRateSnapshot snap = _snapshot ?? PollingRateSnapshot.Empty;
        Graphics g = e.Graphics;
        float s = DeviceDpi / 96f;

        Color accent = p.IsDark ? DarkAccent : LightAccent;
        Color accentHoverFill = p.IsDark ? DarkHoverFill : LightHoverFill;
        Color accentPressedFill = p.IsDark ? DarkPressedFill : LightPressedFill;
        Color neutralLit = p.IsDark ? DarkNeutralDot : LightNeutralDot;
        Color dimDot = Color.FromArgb(p.IsDark ? 46 : 42, p.MutedText);

        var outer = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
        if (outer.Width <= 40f || outer.Height <= 80f)
        {
            _actionRect = RectangleF.Empty;
            return;
        }

        SmoothingMode prevSmoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            float penWidth = Math.Max(1f, s);
            float padX = 16f * s;

            // 1. Outer rounded card
            using (GraphicsPath cardPath = FluentGraphics.CreateRoundedRect(outer, 10f * s))
            using (var bgBrush = new SolidBrush(p.CardBg))
            using (var borderPen = new Pen(p.Border, penWidth))
            {
                g.FillPath(bgBrush, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            // 2. Header strip (height 46 * s)
            float headerH = 46f * s;
            float iconSize = 28f * s;
            var iconRect = new RectangleF(outer.X + padX, outer.Y + ((headerH - iconSize) / 2f), iconSize, iconSize);
            using (GraphicsPath iconPath = FluentGraphics.CreateRoundedRect(iconRect, 6f * s))
            using (var iconBg = new SolidBrush(p.CardSubBg))
            using (var iconBorder = new Pen(p.Border, penWidth))
            {
                g.FillPath(iconBg, iconPath);
                g.DrawPath(iconBorder, iconPath);
            }

            // Vector pulse/ECG polyline inside header icon
            float cx = iconRect.Left;
            float cy = iconRect.Top + (iconRect.Height * 0.54f);
            float w = iconRect.Width;
            float h = iconRect.Height;
            PointF[] wave =
            {
                new(cx + (w * 0.20f), cy),
                new(cx + (w * 0.34f), cy),
                new(cx + (w * 0.43f), cy - (h * 0.22f)),
                new(cx + (w * 0.55f), cy + (h * 0.20f)),
                new(cx + (w * 0.65f), cy - (h * 0.04f)),
                new(cx + (w * 0.80f), cy - (h * 0.04f)),
            };
            using (var wavePen = new Pen(accent, Math.Max(1.4f, 1.75f * s))
            {
                LineJoin = LineJoin.Round,
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            })
            {
                g.DrawLines(wavePen, wave);
            }

            using (var titleFont = ThemePalette.CreateUiFont(10.5f, FontStyle.Bold))
            {
                var titleRect = new Rectangle(
                    (int)Math.Round(iconRect.Right + (10f * s)),
                    (int)Math.Round(outer.Y),
                    (int)Math.Round(200f * s),
                    (int)Math.Round(headerH));
                TextRenderer.DrawText(
                    g,
                    Loc.T("回报率", "Polling Rate"),
                    titleFont,
                    titleRect,
                    p.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Header right status pill
            string pillText = snap.IsMeasuring
                ? Loc.T("测量中", "Measuring")
                : snap.ReadingCount > 0
                    ? Loc.T("已停止", "Stopped")
                    : Loc.T("未开始", "Idle");
            Color pillDotColor = snap.IsMeasuring ? accent : p.MutedText;
            Color pillTextColor = snap.IsMeasuring ? accent : p.MutedText;

            using (var pillFont = ThemePalette.CreateUiFont(8f, snap.IsMeasuring ? FontStyle.Bold : FontStyle.Regular))
            {
                Size pillTextSize = TextRenderer.MeasureText(
                    pillText,
                    pillFont,
                    new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                float dotD = 6f * s;
                float pillH = 24f * s;
                float pillW = (10f * s) + dotD + (6f * s) + pillTextSize.Width + (8f * s);
                var pillRect = new RectangleF(outer.Right - padX - pillW, outer.Y + ((headerH - pillH) / 2f), pillW, pillH);

                using (GraphicsPath pillPath = FluentGraphics.CreateRoundedRect(pillRect, 6f * s))
                using (var pillBg = new SolidBrush(p.CardSubBg))
                using (var pillBorder = new Pen(p.Border, penWidth))
                using (var dotBrush = new SolidBrush(pillDotColor))
                {
                    g.FillPath(pillBg, pillPath);
                    g.DrawPath(pillBorder, pillPath);
                    g.FillEllipse(dotBrush, pillRect.Left + (10f * s), pillRect.Top + ((pillH - dotD) / 2f), dotD, dotD);
                }

                var pillTextRect = new Rectangle(
                    (int)Math.Round(pillRect.Left + (10f * s) + dotD + (4f * s)),
                    (int)Math.Round(pillRect.Top),
                    (int)Math.Round(pillTextSize.Width + (4f * s)),
                    (int)Math.Round(pillH));
                TextRenderer.DrawText(
                    g,
                    pillText,
                    pillFont,
                    pillTextRect,
                    pillTextColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Header separator line
            using (var sepPen = new Pen(p.Separator, 1f))
            {
                float sepY = outer.Y + headerH;
                g.DrawLine(sepPen, outer.Left + 1f, sepY, outer.Right - 1f, sepY);
            }

            // 3. Live readout + Action button row (y = 56 * s, height 68 * s)
            float rowTop = outer.Y + (56f * s);
            float rowH = 68f * s;

            string bigValue = snap.CurrentHz.HasValue
                ? Math.Round(snap.CurrentHz.Value).ToString("0", CultureInfo.InvariantCulture)
                : "--";
            using (var bigFont = ThemePalette.CreateMonoFont(25f, FontStyle.Bold))
            using (var unitFont = ThemePalette.CreateUiFont(10f))
            {
                Size bigSize = TextRenderer.MeasureText(
                    bigValue,
                    bigFont,
                    new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                var bigRect = new Rectangle(
                    (int)Math.Round(outer.X + padX),
                    (int)Math.Round(rowTop),
                    bigSize.Width + (int)Math.Round(6f * s),
                    (int)Math.Round(40f * s));
                TextRenderer.DrawText(
                    g,
                    bigValue,
                    bigFont,
                    bigRect,
                    p.Text,
                    TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                var unitRect = new Rectangle(
                    bigRect.Right + (int)Math.Round(2f * s),
                    bigRect.Top + (int)Math.Round(12f * s),
                    (int)Math.Round(40f * s),
                    (int)Math.Round(24f * s));
                TextRenderer.DrawText(
                    g,
                    "Hz",
                    unitFont,
                    unitRect,
                    p.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            // Subtitle under big readout
            float subY = rowTop + (44f * s);
            int subX = (int)Math.Round(outer.X + padX);
            int subH = (int)Math.Round(20f * s);
            using (var subFont = ThemePalette.CreateUiFont(8.5f))
            using (var subBoldFont = ThemePalette.CreateUiFont(8.5f, FontStyle.Bold))
            {
                if (snap.IsMeasuring && snap.NominalTierHz.HasValue)
                {
                    subX = DrawSegment(g, subX, (int)Math.Round(subY), subH, Loc.T("实时读数 · ", "Live · "), subFont, p.MutedText);
                    DrawSegment(g, subX, (int)Math.Round(subY), subH, Loc.F("{0} Hz档", "{0} Hz tier", snap.NominalTierHz.Value), subBoldFont, accent);
                }
                else if (snap.IsMeasuring)
                {
                    DrawSegment(g, subX, (int)Math.Round(subY), subH, Loc.T("实时读数 · 请移动鼠标", "Live · Move mouse"), subFont, p.MutedText);
                }
                else if (snap.NominalTierHz.HasValue)
                {
                    subX = DrawSegment(g, subX, (int)Math.Round(subY), subH, Loc.T("已停止 · ", "Stopped · "), subFont, p.MutedText);
                    subX = DrawSegment(g, subX, (int)Math.Round(subY), subH, Loc.F("{0} Hz档", "{0} Hz tier", snap.NominalTierHz.Value), subBoldFont, accent);
                    DrawSegment(g, subX, (int)Math.Round(subY), subH, Loc.F(" · 均值 {0:F0} Hz", " · avg {0:F0} Hz", snap.AverageHz ?? 0), subFont, p.MutedText);
                }
                else
                {
                    DrawSegment(g, subX, (int)Math.Round(subY), subH, Loc.T("实时读数 · 点击右侧开始测量", "Live · Click Start to measure"), subFont, p.MutedText);
                }
            }

            // Right action button
            string btnText = snap.IsMeasuring ? Loc.T("停止 · Esc", "Stop · Esc") : Loc.T("开始测量", "Start");
            using (var btnFont = ThemePalette.CreateUiFont(9f, FontStyle.Bold))
            {
                Size btnTextSize = TextRenderer.MeasureText(
                    btnText,
                    btnFont,
                    new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                float btnH = 34f * s;
                float btnW = Math.Max(108f * s, btnTextSize.Width + (28f * s));
                _actionRect = new RectangleF(outer.Right - padX - btnW, rowTop + ((rowH - btnH) / 2f) - (6f * s), btnW, btnH);

                Color btnFill;
                Color btnBorder;
                Color btnFore;
                float btnBorderW;
                if (snap.IsMeasuring)
                {
                    btnFill = _actionPressed ? accentPressedFill : (_actionHovered ? accentHoverFill : p.CardSubBg);
                    btnBorder = accent;
                    btnFore = accent;
                    btnBorderW = Math.Max(1.1f, 1.25f * s);
                }
                else
                {
                    btnFill = _actionPressed ? p.PressedBg : (_actionHovered ? p.HoverBg : p.CardSubBg);
                    btnBorder = _actionHovered ? Color.FromArgb(160, accent) : p.Border;
                    btnFore = p.Text;
                    btnBorderW = penWidth;
                }

                using (GraphicsPath btnPath = FluentGraphics.CreateRoundedRect(_actionRect, 7f * s))
                using (var btnBgBrush = new SolidBrush(btnFill))
                using (var btnBorderPen = new Pen(btnBorder, btnBorderW))
                {
                    g.FillPath(btnBgBrush, btnPath);
                    g.DrawPath(btnBorderPen, btnPath);
                }

                if (Focused && ShowFocusCues)
                {
                    var focusRect = RectangleF.Inflate(_actionRect, -2.5f * s, -2.5f * s);
                    using GraphicsPath focusPath = FluentGraphics.CreateRoundedRect(focusRect, 5f * s);
                    using var focusPen = new Pen(accent, penWidth) { DashStyle = DashStyle.Dot };
                    g.DrawPath(focusPen, focusPath);
                }

                TextRenderer.DrawText(
                    g,
                    btnText,
                    btnFont,
                    Rectangle.Round(_actionRect),
                    btnFore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // 4. Distribution header row (y = 132 * s, height 20 * s)
            float distHeaderY = outer.Y + (132f * s);
            float distHeaderH = 20f * s;
            using (var distFont = ThemePalette.CreateUiFont(8.25f))
            using (var distBoldFont = ThemePalette.CreateUiFont(8.75f, FontStyle.Bold))
            {
                int lx = (int)Math.Round(outer.X + padX);
                lx = DrawSegment(g, lx, (int)Math.Round(distHeaderY), (int)Math.Round(distHeaderH), Loc.T("读数分布", "Distribution"), distFont, p.MutedText);
                string scaleText = snap.ReadingsPerDot == 1
                    ? Loc.T("一点=1次读数", "1 dot = 1 reading")
                    : Loc.F("一点={0}次读数", "1 dot = {0} readings", snap.ReadingsPerDot);
                DrawSegment(g, lx + (int)Math.Round(10f * s), (int)Math.Round(distHeaderY), (int)Math.Round(distHeaderH), scaleText, distFont, p.MutedText);

                string pctText = snap.ReadingCount > 0
                    ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(snap.WithinTenPercentRatio * 100):0}%")
                    : "--%";
                string withinLabel = Loc.T("±10%内", "Within ±10%");
                Size pctSize = TextRenderer.MeasureText(pctText, distBoldFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                Size withinSize = TextRenderer.MeasureText(withinLabel, distFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                int pctX = (int)Math.Round(outer.Right - padX) - pctSize.Width;
                int withinX = pctX - (int)Math.Round(6f * s) - withinSize.Width;
                TextRenderer.DrawText(
                    g,
                    withinLabel,
                    distFont,
                    new Rectangle(withinX, (int)Math.Round(distHeaderY), withinSize.Width + 2, (int)Math.Round(distHeaderH)),
                    p.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(
                    g,
                    pctText,
                    distBoldFont,
                    new Rectangle(pctX, (int)Math.Round(distHeaderY), pctSize.Width + 2, (int)Math.Round(distHeaderH)),
                    p.Text,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            // 5. 40 x 7 Dot Matrix Histogram (y = 158 * s, height 76 * s)
            var plot = new RectangleF(
                outer.X + padX,
                outer.Y + (158f * s),
                Math.Max(40f, outer.Width - (padX * 2f)),
                76f * s);
            float colPitch = plot.Width / PollingRateTracker.BinCount;
            float rowPitch = plot.Height / PollingRateTracker.MaxRows;
            float dotDiameter = Math.Clamp(Math.Min(colPitch, rowPitch) * 0.62f, 4f * s, 7.5f * s);

            float xNeg10 = plot.Left + (10f * colPitch);
            float xCenter = plot.Left + (20f * colPitch);
            float xPos10 = plot.Left + (30f * colPitch);

            // Guide lines behind dots
            using (var dashPen = new Pen(Color.FromArgb(p.IsDark ? 115 : 95, p.MutedText), Math.Max(1f, s)))
            {
                dashPen.DashPattern = new[] { 2.5f, 2.5f };
                g.DrawLine(dashPen, xNeg10, plot.Top, xNeg10, plot.Bottom + (2f * s));
                g.DrawLine(dashPen, xPos10, plot.Top, xPos10, plot.Bottom + (2f * s));
            }

            using (var centerPen = new Pen(Color.FromArgb(p.IsDark ? 70 : 55, p.MutedText), Math.Max(1f, s)))
            {
                g.DrawLine(centerPen, xCenter, plot.Top, xCenter, plot.Bottom + (2f * s));
            }

            int[] litDots = snap.LitDots != null && snap.LitDots.Length == PollingRateTracker.BinCount
                ? snap.LitDots
                : Array.Empty<int>();
            using (var accentBrush = new SolidBrush(accent))
            using (var neutralBrush = new SolidBrush(neutralLit))
            using (var dimBrush = new SolidBrush(dimDot))
            {
                for (int col = 0; col < PollingRateTracker.BinCount; col++)
                {
                    int lit = litDots.Length == PollingRateTracker.BinCount ? litDots[col] : 0;
                    bool inRange = col >= 10 && col <= 29;
                    float dx = plot.Left + ((col + 0.5f) * colPitch) - (dotDiameter / 2f);
                    for (int row = 0; row < PollingRateTracker.MaxRows; row++)
                    {
                        float dy = plot.Bottom - ((row + 0.5f) * rowPitch) - (dotDiameter / 2f);
                        bool isLit = row < lit;
                        Brush b = isLit ? (inRange ? accentBrush : neutralBrush) : dimBrush;
                        g.FillEllipse(b, dx, dy, dotDiameter, dotDiameter);
                    }
                }
            }

            // 6. X-Axis baseline, ticks & labels (y = 238 * s to 260 * s)
            float axisY = outer.Y + (238f * s);
            float tickH = 4f * s;
            using (var axisPen = new Pen(p.Border, Math.Max(1f, s)))
            {
                g.DrawLine(axisPen, plot.Left, axisY, plot.Right, axisY);
                g.DrawLine(axisPen, plot.Left, axisY, plot.Left, axisY + tickH);
                g.DrawLine(axisPen, xNeg10, axisY, xNeg10, axisY + tickH);
                g.DrawLine(axisPen, xCenter, axisY, xCenter, axisY + tickH);
                g.DrawLine(axisPen, xPos10, axisY, xPos10, axisY + tickH);
                g.DrawLine(axisPen, plot.Right, axisY, plot.Right, axisY + tickH);
            }

            int labelY = (int)Math.Round(axisY + tickH + (1f * s));
            int labelH = (int)Math.Round(18f * s);
            using (var axisFont = ThemePalette.CreateUiFont(7.75f))
            using (var axisBoldFont = ThemePalette.CreateUiFont(7.75f, FontStyle.Bold))
            {
                TextRenderer.DrawText(
                    g,
                    "≤−20%",
                    axisFont,
                    new Rectangle((int)Math.Round(plot.Left), labelY, (int)Math.Round(80f * s), labelH),
                    p.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                DrawCenteredAxisLabel(g, xNeg10, labelY, labelH, "−10%", axisFont, p.MutedText, s);

                string tierText = snap.NominalTierHz.HasValue ? $"{snap.NominalTierHz.Value} Hz" : "-- Hz";
                DrawCenteredAxisLabel(
                    g,
                    xCenter,
                    labelY,
                    labelH,
                    tierText,
                    snap.NominalTierHz.HasValue ? axisBoldFont : axisFont,
                    snap.NominalTierHz.HasValue ? accent : p.MutedText,
                    s);

                DrawCenteredAxisLabel(g, xPos10, labelY, labelH, "+10%", axisFont, p.MutedText, s);

                TextRenderer.DrawText(
                    g,
                    "≥+20%",
                    axisFont,
                    new Rectangle((int)Math.Round(plot.Right - (80f * s)), labelY, (int)Math.Round(80f * s), labelH),
                    p.MutedText,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }
        finally
        {
            g.SmoothingMode = prevSmoothing;
        }
    }

    private static int DrawSegment(Graphics g, int x, int y, int h, string text, Font font, Color color)
    {
        Size size = TextRenderer.MeasureText(
            text,
            font,
            new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(
            g,
            text,
            font,
            new Rectangle(x, y, size.Width + 2, h),
            color,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        return x + size.Width;
    }

    private static void DrawCenteredAxisLabel(Graphics g, float centerX, int y, int h, string text, Font font, Color color, float s)
    {
        int w = (int)Math.Round(84f * s);
        var rect = new Rectangle((int)Math.Round(centerX - (w / 2f)), y, w, h);
        TextRenderer.DrawText(
            g,
            text,
            font,
            rect,
            color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}
