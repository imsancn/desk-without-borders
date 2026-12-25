// Copyright (c) 2026 imsancn (Desk without Borders / DWB).
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MouseWithoutBorders.Theme;

/// <summary>
/// Generates DWB's Fluent 2 Infinity (&#x221E;) application icon and adaptive system tray icons.
/// Kept self-contained (zero dependency on Common) so standalone tooling can compile it directly.
/// </summary>
internal static class DwbIconFactory
{
    internal const int IconOne = 0;
    internal const int IconAll = 1;
    internal const int IconSmallClipboard = 2;
    internal const int IconBigClipboard = 3;
    internal const int IconError = 4;

    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    internal static bool IsTaskbarDarkTheme(string userSid = null)
    {
        try
        {
            RegistryKey key = null;
            if (!string.IsNullOrEmpty(userSid))
            {
                key = Registry.Users.OpenSubKey($@"{userSid}\{PersonalizeKeyPath}");
            }

            key ??= Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);
            using (key)
            {
                if (key != null)
                {
                    if (key.GetValue("SystemUsesLightTheme") is int sysLight)
                    {
                        return sysLight == 0;
                    }

                    if (key.GetValue("AppsUseLightTheme") is int appsLight)
                    {
                        return appsLight == 0;
                    }
                }
            }
        }
        catch
        {
            // Fall through to Windows 11 dark taskbar default.
        }

        return true;
    }

    internal static void DrawInfinityGlyph(
        Graphics g,
        RectangleF bounds,
        Color startColor,
        Color endColor,
        Color? crossingShadowColor = null,
        float strokeScale = 1f)
    {
        if (g == null || bounds.Width <= 0f || bounds.Height <= 0f)
        {
            return;
        }

        GraphicsState state = g.Save();
        try
        {
            ConfigureHighQuality(g);

            float sizeRef = Math.Min(bounds.Width, bounds.Height);
            // Optical stroke compensation: bolder at 16-24px, sleeker ribbon at >=48px.
            float strokeRatio = sizeRef <= 20f
                ? 0.142f
                : sizeRef <= 28f
                    ? 0.134f
                    : sizeRef <= 40f
                        ? 0.124f
                        : 0.114f;

            float penWidth = Math.Max(1.6f, sizeRef * strokeRatio * Math.Clamp(strokeScale, 0.5f, 1.8f));

            // Compute loop radii so the outer stroke sits cleanly inside bounds.
            float availW = Math.Max(1f, bounds.Width - penWidth * 1.12f);
            float availH = Math.Max(1f, bounds.Height - penWidth * 1.16f);

            // Actual vertical half-extent of cubic Bezier with control y = ±1.05*ry is 0.7875*ry.
            const float ryFactor = 0.56f;
            const float verticalPeakFactor = 0.7875f * ryFactor;
            float rx = Math.Min(availW * 0.5f, availH * 0.5f / verticalPeakFactor);
            float ry = rx * ryFactor;

            float cx = bounds.X + bounds.Width * 0.5f;
            float cy = bounds.Y + bounds.Height * 0.5f;

            // Clamp pen width softly so both inner loop holes stay unmistakably open.
            penWidth = Math.Min(penWidth, Math.Max(1.5f, rx * 0.44f));

            PointF c = new PointF(cx, cy);
            PointF rApex = new PointF(cx + rx, cy);
            PointF lApex = new PointF(cx - rx, cy);

            // Seg 1 (center -> right apex): upper-right lobe
            PointF s1c1 = new PointF(cx + 0.28f * rx, cy - 1.05f * ry);
            PointF s1c2 = new PointF(cx + rx, cy - 1.05f * ry);

            // Seg 2 (right apex -> center): lower-right lobe
            PointF s2c1 = new PointF(cx + rx, cy + 1.05f * ry);
            PointF s2c2 = new PointF(cx + 0.28f * rx, cy + 1.05f * ry);

            // Seg 3 (center -> left apex): upper-left lobe
            PointF s3c1 = new PointF(cx - 0.28f * rx, cy - 1.05f * ry);
            PointF s3c2 = new PointF(cx - rx, cy - 1.05f * ry);

            // Seg 4 (left apex -> center): lower-left lobe
            PointF s4c1 = new PointF(cx - rx, cy + 1.05f * ry);
            PointF s4c2 = new PointF(cx - 0.28f * rx, cy + 1.05f * ry);

            using GraphicsPath fullLoop = new GraphicsPath();
            fullLoop.AddBezier(c, s1c1, s1c2, rApex);
            fullLoop.AddBezier(rApex, s2c1, s2c2, c);
            fullLoop.AddBezier(c, s3c1, s3c2, lApex);
            fullLoop.AddBezier(lApex, s4c1, s4c2, c);
            fullLoop.CloseFigure();

            RectangleF brushRect = new RectangleF(
                cx - rx - penWidth * 0.6f,
                cy - ry - penWidth * 0.6f,
                (rx + penWidth * 0.6f) * 2f,
                (ry + penWidth * 0.6f) * 2f);

            using LinearGradientBrush brush = new LinearGradientBrush(
                brushRect,
                startColor,
                endColor,
                LinearGradientMode.Horizontal);

            using Pen basePen = new Pen(brush, penWidth)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round,
            };

            g.DrawPath(basePen, fullLoop);

            if (crossingShadowColor.HasValue && sizeRef >= 18f)
            {
                // Subdivide the over-strand (lower-left Seg 4 tail -> center -> upper-right Seg 1 head).
                CubicBezier seg4 = new CubicBezier(lApex, s4c1, s4c2, c);
                CubicBezier seg1 = new CubicBezier(c, s1c1, s1c2, rApex);

                // Subdivide the under-strand (lower-right Seg 2 tail -> center -> upper-left Seg 3 head).
                CubicBezier seg2 = new CubicBezier(rApex, s2c1, s2c2, c);
                CubicBezier seg3 = new CubicBezier(c, s3c1, s3c2, lApex);

                CubicBezier overIn = seg4.SubdivideRight(0.56f);
                CubicBezier overOut = seg1.SubdivideLeft(0.44f);
                CubicBezier underIn = seg2.SubdivideRight(0.50f);
                CubicBezier underOut = seg3.SubdivideLeft(0.50f);

                using GraphicsPath overPath = new GraphicsPath();
                overPath.AddBezier(overIn.P0, overIn.P1, overIn.P2, overIn.P3);
                overPath.AddBezier(overOut.P0, overOut.P1, overOut.P2, overOut.P3);

                using GraphicsPath underPath = new GraphicsPath();
                underPath.AddBezier(underIn.P0, underIn.P1, underIn.P2, underIn.P3);
                underPath.AddBezier(underOut.P0, underOut.P1, underOut.P2, underOut.P3);

                // Clip crossing shadow strictly to the under-strand silhouette so transparent backgrounds stay spotless.
                using GraphicsPath underMask = (GraphicsPath)underPath.Clone();
                using Pen maskPen = new Pen(Color.Black, penWidth + 0.5f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };
                underMask.Widen(maskPen);

                GraphicsState clipState = g.Save();
                try
                {
                    g.SetClip(underMask, CombineMode.Intersect);

                    Color shadow = crossingShadowColor.Value;
                    float outerShadowW = penWidth * 1.65f;
                    float innerShadowW = penWidth * 1.28f;

                    Color softShadow = Color.FromArgb(shadow.A / 2, shadow.R, shadow.G, shadow.B);
                    using Pen softPen = new Pen(softShadow, outerShadowW)
                    {
                        StartCap = LineCap.Flat,
                        EndCap = LineCap.Flat,
                        LineJoin = LineJoin.Round,
                    };
                    using Pen corePen = new Pen(shadow, innerShadowW)
                    {
                        StartCap = LineCap.Flat,
                        EndCap = LineCap.Flat,
                        LineJoin = LineJoin.Round,
                    };

                    g.DrawPath(softPen, overPath);
                    g.DrawPath(corePen, overPath);
                }
                finally
                {
                    g.Restore(clipState);
                }

                // Re-stroke the over-strand cleanly on top of the shadow.
                using Pen overPen = new Pen(brush, penWidth)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };
                g.DrawPath(overPen, overPath);
            }
        }
        finally
        {
            g.Restore(state);
        }
    }

    internal static void DrawInfinityAppTile(Graphics g, RectangleF bounds)
    {
        if (g == null || bounds.Width <= 0f || bounds.Height <= 0f)
        {
            return;
        }

        GraphicsState state = g.Save();
        try
        {
            ConfigureHighQuality(g);

            float size = Math.Min(bounds.Width, bounds.Height);
            float pad = size <= 24f ? size * 0.04f : size * 0.055f;
            RectangleF tileRect = new RectangleF(
                bounds.X + (bounds.Width - size) * 0.5f + pad,
                bounds.Y + (bounds.Height - size) * 0.5f + pad,
                size - pad * 2f,
                size - pad * 2f);

            float radius = tileRect.Width * 0.22f;

            // Subtle drop shadow at >= 32px.
            if (size >= 32f)
            {
                float shadowOffsetY = Math.Max(1f, size * 0.018f);
                RectangleF shadowRect = new RectangleF(tileRect.X, tileRect.Y + shadowOffsetY, tileRect.Width, tileRect.Height);
                using GraphicsPath shadowPath = CreateRoundedRectPath(shadowRect, radius);
                using SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(46, 5, 28, 72));
                g.FillPath(shadowBrush, shadowPath);
            }

            using GraphicsPath tilePath = CreateRoundedRectPath(tileRect, radius);

            // Diagonal Fluent cobalt-to-azure gradient (#084FB8 -> #0078D4 -> #1CB2F5).
            using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                new PointF(tileRect.Left, tileRect.Top),
                new PointF(tileRect.Right, tileRect.Bottom),
                ColorTranslator.FromHtml("#084FB8"),
                ColorTranslator.FromHtml("#1CB2F5")))
            {
                ColorBlend blend = new ColorBlend(3)
                {
                    Colors = new[]
                    {
                        ColorTranslator.FromHtml("#084FB8"),
                        ColorTranslator.FromHtml("#0078D4"),
                        ColorTranslator.FromHtml("#1CB2F5"),
                    },
                    Positions = new[] { 0f, 0.50f, 1f },
                };
                bgBrush.InterpolationColors = blend;
                g.FillPath(bgBrush, tilePath);
            }

            // Soft top-left radial specular glow clipped inside the tile (no hard horizontal seam).
            GraphicsState tileClip = g.Save();
            try
            {
                g.SetClip(tilePath, CombineMode.Intersect);
                RectangleF glowRect = new RectangleF(
                    tileRect.X - tileRect.Width * 0.25f,
                    tileRect.Y - tileRect.Height * 0.35f,
                    tileRect.Width * 1.15f,
                    tileRect.Height * 0.95f);
                using GraphicsPath glowPath = new GraphicsPath();
                glowPath.AddEllipse(glowRect);
                using PathGradientBrush glowBrush = new PathGradientBrush(glowPath)
                {
                    CenterPoint = new PointF(tileRect.X + tileRect.Width * 0.24f, tileRect.Y + tileRect.Height * 0.10f),
                    CenterColor = Color.FromArgb(46, 255, 255, 255),
                    SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) },
                };
                g.FillEllipse(glowBrush, glowRect);
            }
            finally
            {
                g.Restore(tileClip);
            }

            // Translucent inner rim highlight.
            float rimWidth = size <= 24f ? 0.85f : Math.Max(1f, size * 0.015f);
            RectangleF rimRect = RectangleF.Inflate(tileRect, -rimWidth * 0.5f, -rimWidth * 0.5f);
            using (GraphicsPath rimPath = CreateRoundedRectPath(rimRect, Math.Max(1f, radius - rimWidth * 0.5f)))
            using (Pen rimPen = new Pen(Color.FromArgb(72, 255, 255, 255), rimWidth))
            {
                g.DrawPath(rimPen, rimPath);
            }

            // Centered luminous white-to-ice-cyan interlocking infinity ribbon.
            float insetX = tileRect.Width * (size <= 24f ? 0.09f : 0.125f);
            float insetY = tileRect.Height * (size <= 24f ? 0.10f : 0.135f);
            RectangleF glyphBounds = new RectangleF(
                tileRect.X + insetX,
                tileRect.Y + insetY,
                tileRect.Width - insetX * 2f,
                tileRect.Height - insetY * 2f);

            // Subtle cobalt drop glow behind the glyph on larger icons.
            if (size >= 48f)
            {
                RectangleF glowBounds = new RectangleF(glyphBounds.X, glyphBounds.Y + Math.Max(1f, size * 0.015f), glyphBounds.Width, glyphBounds.Height);
                DrawInfinityGlyph(
                    g,
                    glowBounds,
                    Color.FromArgb(42, 4, 34, 84),
                    Color.FromArgb(42, 4, 34, 84),
                    crossingShadowColor: null,
                    strokeScale: 1.04f);
            }

            DrawInfinityGlyph(
                g,
                glyphBounds,
                ColorTranslator.FromHtml("#FFFFFF"),
                ColorTranslator.FromHtml("#DCF5FF"),
                crossingShadowColor: Color.FromArgb(105, 5, 42, 102),
                strokeScale: size <= 24f ? 1.06f : 1.02f);
        }
        finally
        {
            g.Restore(state);
        }
    }

    internal static Bitmap RenderAppIconBitmap(int size)
    {
        int s = Math.Max(16, size);
        Bitmap bm = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bm))
        {
            g.Clear(Color.Transparent);
            DrawInfinityAppTile(g, new RectangleF(0f, 0f, s, s));
        }

        return bm;
    }

    internal static Bitmap RenderTrayIconBitmap(
        int size,
        int curIcon,
        int iconCode,
        bool isConnected,
        bool? isTaskbarDarkOverride = null)
    {
        int s = Math.Max(16, size);
        bool isDark = isTaskbarDarkOverride ?? IsTaskbarDarkTheme();

        Color startColor;
        Color endColor;
        Color crossingShadow;
        Color? badgeColor;

        if (iconCode == IconError)
        {
            startColor = isDark ? ColorTranslator.FromHtml("#FFFFFF") : ColorTranslator.FromHtml("#334155");
            endColor = isDark ? ColorTranslator.FromHtml("#FCA5A5") : ColorTranslator.FromHtml("#DC2626");
            crossingShadow = isDark ? Color.FromArgb(135, 16, 20, 26) : Color.FromArgb(105, 15, 23, 42);
            badgeColor = ColorTranslator.FromHtml("#EF4444");
        }
        else if (iconCode == IconBigClipboard)
        {
            startColor = isDark ? ColorTranslator.FromHtml("#FFFFFF") : ColorTranslator.FromHtml("#005FB8");
            endColor = isDark ? ColorTranslator.FromHtml("#58D1FF") : ColorTranslator.FromHtml("#0078D4");
            crossingShadow = isDark ? Color.FromArgb(135, 12, 24, 38) : Color.FromArgb(105, 0, 52, 108);
            badgeColor = ColorTranslator.FromHtml("#FBBF24");
        }
        else if (iconCode == IconSmallClipboard)
        {
            startColor = isDark ? ColorTranslator.FromHtml("#FFFFFF") : ColorTranslator.FromHtml("#005FB8");
            endColor = isDark ? ColorTranslator.FromHtml("#58D1FF") : ColorTranslator.FromHtml("#0078D4");
            crossingShadow = isDark ? Color.FromArgb(135, 12, 24, 38) : Color.FromArgb(105, 0, 52, 108);
            badgeColor = ColorTranslator.FromHtml("#38BDF8");
        }
        else if (curIcon == IconAll)
        {
            // All-PC multicast mode: luminous gold/amber accent.
            startColor = isDark ? ColorTranslator.FromHtml("#FFFBEB") : ColorTranslator.FromHtml("#B45309");
            endColor = isDark ? ColorTranslator.FromHtml("#F59E0B") : ColorTranslator.FromHtml("#D97706");
            crossingShadow = isDark ? Color.FromArgb(145, 64, 34, 4) : Color.FromArgb(105, 92, 42, 6);
            badgeColor = ColorTranslator.FromHtml("#F59E0B");
        }
        else if (isConnected)
        {
            startColor = isDark ? ColorTranslator.FromHtml("#FFFFFF") : ColorTranslator.FromHtml("#005FB8");
            endColor = isDark ? ColorTranslator.FromHtml("#58D1FF") : ColorTranslator.FromHtml("#0078D4");
            crossingShadow = isDark ? Color.FromArgb(135, 12, 24, 38) : Color.FromArgb(105, 0, 52, 108);
            badgeColor = ColorTranslator.FromHtml("#22C55E");
        }
        else
        {
            // Disconnected muted silhouette.
            startColor = isDark ? ColorTranslator.FromHtml("#B8C2D0") : ColorTranslator.FromHtml("#64748B");
            endColor = isDark ? ColorTranslator.FromHtml("#8B98AB") : ColorTranslator.FromHtml("#475569");
            crossingShadow = isDark ? Color.FromArgb(125, 22, 28, 36) : Color.FromArgb(100, 30, 41, 59);
            badgeColor = ColorTranslator.FromHtml("#94A3B8");
        }

        Bitmap bm = new Bitmap(s, s, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bm))
        {
            g.Clear(Color.Transparent);
            ConfigureHighQuality(g);

            float padX = s <= 24 ? s * 0.03f : s * 0.045f;
            // Shift glyph slightly upward so the bottom-right status badge reads cleanly without crowding.
            float padTop = s <= 20 ? s * 0.02f : s <= 24 ? s * 0.03f : s * 0.055f;
            float padBottom = s <= 20 ? s * 0.19f : s <= 24 ? s * 0.16f : s * 0.15f;
            RectangleF glyphBounds = new RectangleF(
                padX,
                padTop,
                s - padX * 2f,
                s - padTop - padBottom);

            DrawInfinityGlyph(
                g,
                glyphBounds,
                startColor,
                endColor,
                crossingShadowColor: crossingShadow,
                strokeScale: s <= 24 ? 1.10f : 1.06f);

            if (badgeColor.HasValue)
            {
                float dotDiameter = Math.Max(4.5f, s * (s <= 20 ? 0.285f : s <= 28 ? 0.28f : 0.265f));
                float haloPad = Math.Max(0.95f, s * (s <= 20 ? 0.058f : 0.055f));
                float margin = s <= 20 ? 0.55f : Math.Max(0.8f, s * 0.042f);

                float dotX = s - dotDiameter - margin;
                float dotY = s - dotDiameter - margin;

                RectangleF dotRect = new RectangleF(dotX, dotY, dotDiameter, dotDiameter);
                RectangleF cutoutRect = RectangleF.Inflate(dotRect, haloPad, haloPad);

                // Transparent cutout punch so the badge separates crisply on any taskbar wallpaper.
                CompositingMode prevMode = g.CompositingMode;
                g.CompositingMode = CompositingMode.SourceCopy;
                using (SolidBrush clearBrush = new SolidBrush(Color.Transparent))
                {
                    g.FillEllipse(clearBrush, cutoutRect);
                }
                g.CompositingMode = prevMode;

                using (SolidBrush dotBrush = new SolidBrush(badgeColor.Value))
                {
                    g.FillEllipse(dotBrush, dotRect);
                }

                // Subtle inner rim highlight at larger sizes for Fluent depth.
                if (s >= 48)
                {
                    float rimW = Math.Max(0.8f, s * 0.015f);
                    using Pen rimPen = new Pen(Color.FromArgb(isDark ? 65 : 80, 255, 255, 255), rimW);
                    g.DrawEllipse(rimPen, RectangleF.Inflate(dotRect, -rimW, -rimW));
                }
            }
        }

        return bm;
    }

    internal static Icon CreateAppIcon(int size = 32)
    {
        using Bitmap bm = RenderAppIconBitmap(size);
        return CreateIconFromBitmap(bm);
    }

    internal static Icon CreateTrayIcon(
        int curIcon,
        int iconCode,
        bool isConnected,
        bool? isTaskbarDarkOverride = null)
    {
        int iconSize = Math.Clamp(SystemInformation.SmallIconSize.Width, 16, 48);
        // Render at least 32px for crisp downscaling on HiDPI Windows 11 taskbars.
        int renderSize = Math.Max(32, iconSize);
        using Bitmap bm = RenderTrayIconBitmap(renderSize, curIcon, iconCode, isConnected, isTaskbarDarkOverride);
        return CreateIconFromBitmap(bm);
    }

    private static Icon CreateIconFromBitmap(Bitmap bm)
    {
        IntPtr hIcon = bm.GetHicon();
        try
        {
            using Icon temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static void ConfigureHighQuality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.CompositingQuality = CompositingQuality.HighQuality;
    }

    private static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
    {
        float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        GraphicsPath path = new GraphicsPath();
        if (d <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
        path.CloseFigure();
        return path;
    }

    private readonly struct CubicBezier
    {
        public readonly PointF P0;
        public readonly PointF P1;
        public readonly PointF P2;
        public readonly PointF P3;

        public CubicBezier(PointF p0, PointF p1, PointF p2, PointF p3)
        {
            P0 = p0;
            P1 = p1;
            P2 = p2;
            P3 = p3;
        }

        public CubicBezier SubdivideLeft(float t)
        {
            PointF a = Lerp(P0, P1, t);
            PointF b = Lerp(P1, P2, t);
            PointF c = Lerp(P2, P3, t);
            PointF d = Lerp(a, b, t);
            PointF e = Lerp(b, c, t);
            PointF f = Lerp(d, e, t);
            return new CubicBezier(P0, a, d, f);
        }

        public CubicBezier SubdivideRight(float t)
        {
            PointF a = Lerp(P0, P1, t);
            PointF b = Lerp(P1, P2, t);
            PointF c = Lerp(P2, P3, t);
            PointF d = Lerp(a, b, t);
            PointF e = Lerp(b, c, t);
            PointF f = Lerp(d, e, t);
            return new CubicBezier(f, e, c, P3);
        }

        private static PointF Lerp(PointF p, PointF q, float t)
        {
            return new PointF(p.X + (q.X - p.X) * t, p.Y + (q.Y - p.Y) * t);
        }
    }
}
