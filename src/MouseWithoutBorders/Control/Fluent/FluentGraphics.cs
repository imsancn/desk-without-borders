// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;

using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders.Controls.Fluent;

internal static class FluentGraphics
{
    internal static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0f || bounds.Height <= 0f)
        {
            return path;
        }

        float diameter = Math.Min(Math.Max(0f, radius) * 2f, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 0.1f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var arc = new RectangleF(bounds.Location, new SizeF(diameter, diameter));

        path.AddArc(arc, 180f, 90f);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270f, 90f);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0f, 90f);
        arc.X = bounds.Left;
        path.AddArc(arc, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    internal static void DrawDwbGlyph(Graphics g, RectangleF bounds, Color color)
    {
        if (g == null || bounds.Width <= 2f || bounds.Height <= 2f)
        {
            return;
        }

        Color endColor = Color.FromArgb(
            color.A,
            Math.Min(255, color.R + 24),
            Math.Min(255, color.G + 24),
            Math.Min(255, color.B + 24));
        DwbIconFactory.DrawInfinityGlyph(g, bounds, color, endColor, crossingShadowColor: null, strokeScale: 1f);
    }

    internal static void DrawShieldIcon(Graphics g, RectangleF bounds, Color color)
    {
        if (g == null || bounds.Width <= 2f || bounds.Height <= 2f)
        {
            return;
        }

        SmoothingMode prevMode = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            float size = Math.Min(bounds.Width, bounds.Height);
            float cx = bounds.X + (bounds.Width / 2f);
            float cy = bounds.Y + (bounds.Height / 2f);
            float w = size * 0.72f;
            float h = size * 0.84f;
            float top = cy - (h / 2f);
            float left = cx - (w / 2f);
            float right = cx + (w / 2f);
            float bottom = cy + (h / 2f);
            float shoulderY = top + (h * 0.16f);
            float taperY = top + (h * 0.56f);

            using var shield = new GraphicsPath();
            shield.AddLine(cx, top, right, shoulderY);
            shield.AddLine(right, shoulderY, right, taperY);
            shield.AddBezier(right, taperY, right, top + (h * 0.78f), cx + (w * 0.22f), bottom - (h * 0.08f), cx, bottom);
            shield.AddBezier(cx, bottom, cx - (w * 0.22f), bottom - (h * 0.08f), left, top + (h * 0.78f), left, taperY);
            shield.AddLine(left, taperY, left, shoulderY);
            shield.CloseFigure();

            float stroke = Math.Max(1.3f, size * 0.09f);
            using var pen = new Pen(color, stroke)
            {
                LineJoin = LineJoin.Round,
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            };

            g.DrawPath(pen, shield);

            // Checkmark inside shield.
            PointF p1 = new(cx - (w * 0.21f), cy + (h * 0.02f));
            PointF p2 = new(cx - (w * 0.04f), cy + (h * 0.19f));
            PointF p3 = new(cx + (w * 0.24f), cy - (h * 0.13f));
            g.DrawLines(pen, new[] { p1, p2, p3 });
        }
        finally
        {
            g.SmoothingMode = prevMode;
        }
    }
}
