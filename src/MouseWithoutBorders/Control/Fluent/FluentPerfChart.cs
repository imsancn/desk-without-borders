// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Controls.Fluent;

internal sealed class FluentPerfChart : Control, IThemeAware
{
    private ThemePalette _palette = ThemeManager.Current;
    private IReadOnlyList<PerfHistoryPoint> _history = Array.Empty<PerfHistoryPoint>();
    private bool _compactMode;

    internal FluentPerfChart()
    {
        SetStyle(
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
        ResizeRedraw = true;
        TabStop = false;
        Size = new Size(480, 148);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool CompactMode
    {
        get => _compactMode;
        set
        {
            if (_compactMode != value)
            {
                _compactMode = value;
                Invalidate();
            }
        }
    }

    internal void SetHistory(IReadOnlyList<PerfHistoryPoint> history)
    {
        _history = history ?? Array.Empty<PerfHistoryPoint>();
        Invalidate();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        Color parentBg = p.CardBg;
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
        Graphics g = e.Graphics;
        float s = DeviceDpi / 96f;

        SmoothingMode prev = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            var outer = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
            if (outer.Width <= 10f || outer.Height <= 10f)
            {
                return;
            }

            using (GraphicsPath bgPath = FluentGraphics.CreateRoundedRect(outer, (_compactMode ? 6f : 8f) * s))
            using (var bgBrush = new SolidBrush(_compactMode ? p.CardSubBg : p.CardBg))
            using (var borderPen = new Pen(p.Border, Math.Max(1f, s)))
            {
                g.FillPath(bgBrush, bgPath);
                if (_compactMode)
                {
                    g.DrawPath(borderPen, bgPath);
                }
            }

            float padX = (_compactMode ? 8f : 14f) * s;
            float headerH = _compactMode ? 4f * s : 24f * s;
            float padBottom = (_compactMode ? 6f : 10f) * s;
            var plot = new RectangleF(
                outer.X + padX,
                outer.Y + headerH,
                Math.Max(10f, outer.Width - (padX * 2f)),
                Math.Max(10f, outer.Height - headerH - padBottom));

            // Horizontal guide lines.
            using (var gridPen = new Pen(Color.FromArgb(p.IsDark ? 55 : 40, p.Border), 1f))
            {
                gridPen.DashStyle = DashStyle.Dot;
                int rows = _compactMode ? 2 : 3;
                for (int i = 0; i <= rows; i++)
                {
                    float gy = plot.Top + (plot.Height * i / rows);
                    g.DrawLine(gridPen, plot.Left, gy, plot.Right, gy);
                }
            }

            int count = _history.Count;
            double maxLatency = 5.0;
            int maxBacklog = 4;
            for (int i = 0; i < count; i++)
            {
                if (_history[i].LatencyMs > maxLatency)
                {
                    maxLatency = _history[i].LatencyMs;
                }

                if (_history[i].RxBacklogFrames > maxBacklog)
                {
                    maxBacklog = _history[i].RxBacklogFrames;
                }
            }

            maxLatency *= 1.15;
            maxBacklog = (int)Math.Ceiling(maxBacklog * 1.2);

            if (!_compactMode)
            {
                using var legendFont = ThemePalette.CreateUiFont(7.75f);
                using var accentBrush = new SolidBrush(p.Accent);
                using var warnBrush = new SolidBrush(p.Warn);

                double lastLat = count > 0 ? _history[count - 1].LatencyMs : 0;
                int lastRx = count > 0 ? _history[count - 1].RxBacklogFrames : 0;

                float dot = 7f * s;
                float ly = outer.Y + (8f * s);
                float lx = outer.X + padX;
                g.FillEllipse(accentBrush, lx, ly + (2f * s), dot, dot);
                string latLabel = Loc.F("延迟 {0:F1} ms", "Latency {0:F1} ms", lastLat);
                var latSize = TextRenderer.MeasureText(latLabel, legendFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, latLabel, legendFont, new Point((int)(lx + dot + (4f * s)), (int)(ly - (1f * s))), p.Text, TextFormatFlags.NoPrefix);

                float bx = lx + dot + (4f * s) + latSize.Width + (14f * s);
                g.FillEllipse(warnBrush, bx, ly + (2f * s), dot, dot);
                string rxLabel = Loc.F("堆积 {0} 帧", "Backlog {0} fr", lastRx);
                TextRenderer.DrawText(g, rxLabel, legendFont, new Point((int)(bx + dot + (4f * s)), (int)(ly - (1f * s))), p.Text, TextFormatFlags.NoPrefix);

                string scaleText = Loc.F("量程 {0:F1} ms / {1} 帧（最近 60s）", "Range {0:F1} ms / {1} fr (last 60s)", maxLatency, maxBacklog);
                var scaleRect = new Rectangle((int)plot.Left, (int)(ly - (1f * s)), (int)plot.Width, (int)(18f * s));
                TextRenderer.DrawText(g, scaleText, legendFont, scaleRect, p.MutedText, TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            if (count < 2)
            {
                using var hintFont = ThemePalette.CreateUiFont(_compactMode ? 7.5f : 8.5f);
                TextRenderer.DrawText(
                    g,
                    Loc.T("等待采样数据...", "Waiting for samples..."),
                    hintFont,
                    Rectangle.Round(plot),
                    p.MutedText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                return;
            }

            var latPoints = new PointF[count];
            var rxPoints = new PointF[count];
            for (int i = 0; i < count; i++)
            {
                float x = plot.Left + (plot.Width * i / (count - 1f));
                float latNorm = (float)Math.Clamp(_history[i].LatencyMs / maxLatency, 0.0, 1.0);
                float rxNorm = (float)Math.Clamp(_history[i].RxBacklogFrames / (double)maxBacklog, 0.0, 1.0);
                latPoints[i] = new PointF(x, plot.Bottom - (latNorm * plot.Height));
                rxPoints[i] = new PointF(x, plot.Bottom - (rxNorm * plot.Height));
            }

            // Area fill for latency series.
            using (var areaPath = new GraphicsPath())
            {
                areaPath.AddLine(plot.Left, plot.Bottom, latPoints[0].X, latPoints[0].Y);
                areaPath.AddLines(latPoints);
                areaPath.AddLine(latPoints[count - 1].X, latPoints[count - 1].Y, plot.Right, plot.Bottom);
                areaPath.CloseFigure();

                using var areaBrush = new LinearGradientBrush(
                    plot,
                    Color.FromArgb(p.IsDark ? 68 : 48, p.Accent),
                    Color.FromArgb(4, p.Accent),
                    LinearGradientMode.Vertical);
                g.FillPath(areaBrush, areaPath);
            }

            // Latency line.
            using (var latPen = new Pen(p.Accent, Math.Max(1.4f, (_compactMode ? 1.5f : 1.85f) * s))
            {
                LineJoin = LineJoin.Round,
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            })
            {
                g.DrawLines(latPen, latPoints);
            }

            // RX backlog line.
            using (var rxPen = new Pen(p.Warn, Math.Max(1.25f, (_compactMode ? 1.3f : 1.6f) * s))
            {
                LineJoin = LineJoin.Round,
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            })
            {
                g.DrawLines(rxPen, rxPoints);
            }
        }
        finally
        {
            g.SmoothingMode = prev;
        }
    }
}
