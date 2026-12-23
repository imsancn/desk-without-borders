// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

using static MouseWithoutBorders.NativeMethods;

namespace MouseWithoutBorders
{
    internal sealed partial class FormDot : System.Windows.Forms.Form
    {
        private const int DotSize = 16;
        private int left;
        private int top;
        private IntPtr transparentCursorHandle;

        internal FormDot()
        {
            InitializeComponent();
            Cursor = CreateTransparentCursor();
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        public void ShowAt(int centerX, int centerY)
        {
            this.left = centerX - (DotSize / 2);
            this.top = centerY - (DotSize / 2);
            if (!Visible)
            {
                Show();
            }

            MoveMe();
        }

        public void HideDot()
        {
            if (Visible)
            {
                Hide();
            }

            if (IsHandleCreated)
            {
                _ = NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
            }
        }

        private void DisposeCustomCursor()
        {
            if (transparentCursorHandle != IntPtr.Zero)
            {
                _ = NativeMethods.DestroyCursor(transparentCursorHandle);
                transparentCursorHandle = IntPtr.Zero;
            }
        }

        private Cursor CreateTransparentCursor()
        {
            const int cursorSize = 32;
            const int maskBytes = cursorSize * cursorSize / 8;
            byte[] andMask = new byte[maskBytes];
            Array.Fill(andMask, (byte)0xFF);
            byte[] xorMask = new byte[maskBytes];

            transparentCursorHandle = NativeMethods.CreateCursor(
                NativeMethods.GetModuleHandle(null),
                0,
                0,
                cursorSize,
                cursorSize,
                andMask,
                xorMask);

            return transparentCursorHandle != IntPtr.Zero
                ? new Cursor(transparentCursorHandle)
                : CreateDotCursor();
        }

        private Cursor CreateCursor(Bitmap bmp, int xHotSpot, int yHotSpot)
        {
            IconInfo tmp = default;
            tmp.xHotspot = xHotSpot;
            tmp.yHotspot = yHotSpot;
            tmp.fIcon = false;
            tmp.hbmColor = bmp.GetHbitmap();
            tmp.hbmMask = bmp.GetHbitmap();
            return new Cursor(NativeMethods.CreateIconIndirect(ref tmp));
        }

        private Cursor CreateDotCursor()
        {
            Bitmap bitmap = new(32, 32, PixelFormat.Format24bppRgb);
            bitmap.MakeTransparent(Color.Black);
            Graphics g = Graphics.FromImage(bitmap);
            g.DrawLine(Pens.Gray, 0, 0, 1, 1);
            Cursor c = CreateCursor(bitmap, 0, 0);
            bitmap.Dispose();
            return c;
        }

        private void FormDot_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
            }
        }

        private void FormDot_Shown(object sender, EventArgs e)
        {
            MoveMe();
        }

        private void MoveMe()
        {
            if (IsHandleCreated)
            {
                _ = NativeMethods.SetWindowPos(
                    Handle,
                    NativeMethods.HWND_TOPMOST,
                    left,
                    top,
                    DotSize,
                    DotSize,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            }
            else
            {
                Left = left;
                Top = top;
                Width = DotSize;
                Height = DotSize;
            }
        }

        private void FormDot_Click(object sender, EventArgs e)
        {
            IntPtr foreGroundWindow = NativeMethods.GetForegroundWindow();
            Program.FormHelper.SendLog($"{nameof(FormDot_Click)}.Foreground window ({foreGroundWindow}) is " + (foreGroundWindow == Handle ? string.Empty : "not ") + $"the dot form: {Program.DotForm.Handle}.");
        }

        private void FormDot_VisibleChanged(object sender, EventArgs e)
        {
            if (Visible)
            {
                MoveMe();
            }
        }
    }
}
