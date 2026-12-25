// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

// <summary>
//     Create a customed cursor.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

using MouseWithoutBorders.Core;

// Disable the warning to preserve original code
#pragma warning disable CA1716
namespace MouseWithoutBorders.Class
#pragma warning restore CA1716
{
    internal struct IconInfo
    {
        // Suppress warning to match COM names
        #pragma warning disable SA1307
        internal bool fIcon;
        internal int xHotspot;
        internal int yHotspot;
        internal IntPtr hbmMask;
        internal IntPtr hbmColor;
        #pragma warning restore SA1307
    }

    internal class CustomCursor
    {
        private CustomCursor()
        {
        }

        internal static Cursor CreateCursor(Bitmap bmp, int xHotSpot, int yHotSpot)
        {
            IconInfo tmp = default;
            tmp.xHotspot = xHotSpot;
            tmp.yHotspot = yHotSpot;
            tmp.fIcon = false;

            // GetIconInfo(bmp.GetHicon(), ref tmp);
            tmp.hbmColor = bmp.GetHbitmap();
            tmp.hbmMask = bmp.GetHbitmap();
            return new Cursor(NativeMethods.CreateIconIndirect(ref tmp));
        }

        internal static Cursor CreateDotCursor()
        {
            Bitmap bitmap = new(32, 32, PixelFormat.Format24bppRgb);
            bitmap.MakeTransparent(Color.Black);
            Graphics g = Graphics.FromImage(bitmap);
            g.DrawLine(Pens.Gray, 0, 0, 1, 1);
            Cursor c = CreateCursor(bitmap, 0, 0);
            bitmap.Dispose();
            return c;
        }

        private static readonly LatestUiUpdate<Point> CursorUpdate = new(ApplyCursor);
        private static int hiding;

        internal static void ShowFakeMouseCursor(int x, int y)
        {
            bool hide = x == int.MinValue || y == int.MinValue || !Setting.Values.DrawMouse;
            if (CursorUpdate.IsIdle && Common.MouseCursorForm == null)
            {
                if (hide)
                {
                    return;
                }

                // The hook thread also handles injected movement. Avoid posting
                // a no-op to its message pump for every visible system cursor.
                var info = new NativeMethods.CURSORINFO { cbSize = Marshal.SizeOf<NativeMethods.CURSORINFO>() };
                if (NativeMethods.GetCursorInfo(ref info) && info.flags == 1)
                {
                    return;
                }
            }

            CursorUpdate.Post(Common.InputCallbackForm, hide ? new Point(int.MinValue, int.MinValue) : new Point(x, y));
        }

        private static void ApplyCursor(Point point)
        {
            var form = Common.MouseCursorForm;
            if (form?.IsDisposed == true)
            {
                Common.MouseCursorForm = form = null;
            }

            var info = new NativeMethods.CURSORINFO { cbSize = Marshal.SizeOf<NativeMethods.CURSORINFO>() };
            if (!Setting.Values.DrawMouse || !NativeMethods.GetCursorInfo(ref info) || info.flags == 1)
            {
                Common.MouseCursorForm = null;
                form?.Dispose();
                return;
            }

            if (point.X == int.MinValue || point.Y == int.MinValue)
            {
                hiding = 3;
            }

            if (hiding > 0)
            {
                hiding--;
                form?.Hide();
                return;
            }

            if (form == null)
            {
                Common.MouseCursorForm = form = new FrmMouseCursor { Text = string.Empty, TopMost = true };
            }

            form.SetBounds(point.X + 1, point.Y + 1, 32, 32);
            if (!form.Visible)
            {
                form.Show();
            }
        }
    }
}
