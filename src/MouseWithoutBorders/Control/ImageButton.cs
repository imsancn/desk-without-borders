// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace MouseWithoutBorders
{
    public partial class ImageButton : PictureBox
    {
        public ImageButton()
        {
            InitializeComponent();
            UpdateEnabledState();
        }

        [Category("Appearance")]
        [Description("Image to show when Mouse is pressed on button")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Image DownImage { get; set; }

        private Image _normalImage;

        [Category("Appearance")]
        [Description("Image to show when button is in normal state")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Image NormalImage
        {
            get => _normalImage;
            set
            {
                _normalImage = value;
                UpdateEnabledState();
            }
        }

        [Category("Appearance")]
        [Description("Image to show when Mouse hovers over button")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Image HoverImage { get; set; }

        [Category("Appearance")]
        [Description("Image to show when button is disabled")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Image DisabledImage { get; set; }

        [Category("Appearance")]
        [Description("Optional localized text rendered directly over a rounded button background")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string OverlayText { get; set; }

        [Category("Appearance")]
        [Description("Base background color when OverlayText is set")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color OverlayBackColor { get; set; } = Color.FromArgb(0, 120, 212);

        [Category("Appearance")]
        [Description("Text color when OverlayText is set")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color OverlayForeColor { get; set; } = Color.White;

        private bool _hovering;
        private bool _buttonDown;

        protected override void OnPaint(PaintEventArgs pe)
        {
            if (string.IsNullOrEmpty(OverlayText))
            {
                base.OnPaint(pe);
                return;
            }

            var g = pe.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color fillColor = OverlayBackColor;
            Color textColor = OverlayForeColor;
            if (!Enabled)
            {
                fillColor = Color.FromArgb(180, 180, 180);
                textColor = Color.FromArgb(240, 240, 240);
            }
            else if (_buttonDown)
            {
                fillColor = ControlPaint.Dark(OverlayBackColor, 0.2f);
            }
            else if (_hovering)
            {
                fillColor = ControlPaint.Light(OverlayBackColor, 0.15f);
            }

            var rect = new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
            int radius = Math.Min(6, Math.Min(rect.Width, rect.Height) / 2);
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();

            using var brush = new SolidBrush(fillColor);
            g.FillPath(brush, path);

            using var font = new Font("Microsoft YaHei UI", Math.Max(9f, Math.Min(11f, Height * 0.34f)), FontStyle.Bold);
            TextRenderer.DrawText(
                g,
                OverlayText,
                font,
                rect,
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        private void RefreshIfOverlay()
        {
            if (!string.IsNullOrEmpty(OverlayText))
            {
                Invalidate();
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            UpdateEnabledState();
            RefreshIfOverlay();
            base.OnVisibleChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            UpdateEnabledState();
            RefreshIfOverlay();
            base.OnEnabledChanged(e);
        }

        protected override void OnLoadCompleted(AsyncCompletedEventArgs e)
        {
            UpdateEnabledState();
            base.OnLoadCompleted(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool wasHovering = _hovering;
            _hovering = true;
            if (Enabled)
            {
                if (_buttonDown)
                {
                    if (DownImage != null && Image != DownImage)
                    {
                        Image = DownImage;
                    }
                }
                else
                {
                    Image = HoverImage ?? NormalImage;
                }
            }

            if (!wasHovering)
            {
                RefreshIfOverlay();
            }

            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _buttonDown = true;
            if (Enabled)
            {
                _ = Focus();
                if (DownImage != null)
                {
                    Image = DownImage;
                }
            }

            RefreshIfOverlay();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _buttonDown = false;
            if (Enabled)
            {
                if (_hovering)
                {
                    if (HoverImage != null)
                    {
                        Image = HoverImage;
                    }
                }
                else
                {
                    Image = NormalImage;
                }
            }

            RefreshIfOverlay();
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovering = false;
            UpdateEnabledState();
            RefreshIfOverlay();
            base.OnMouseLeave(e);
        }

        private void UpdateEnabledState()
        {
            if (Enabled)
            {
                Image = _hovering && HoverImage != null ? HoverImage : NormalImage;
            }
            else
            {
                if (DisabledImage != null)
                {
                    Image = DisabledImage;
                }
            }
        }
    }
}
