// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Form.Settings;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    public partial class SettingsForm : System.Windows.Forms.Form
    {
        private SettingsFormPage _currentPage;

        public SettingsForm()
        {
            InitializeComponent();

            ThemeManager.ApplyFormChrome(this);
            ThemeManager.ThemeChanged += OnThemeChanged;

            toolTipManual.ToolTipTitle = "桌无界";
            Text = "桌无界 - 快速配对向导";

            Logger.LogDebug("FIRST RUN, SHOWING THE FIRST SETUP PAGE.");

            Logger.LogDebug($"{nameof(Common.RunWithNoAdminRight)} = {Common.RunWithNoAdminRight}");

            // In standalone mode, always show the IP-first pairing home page.
            SetControlPage(new SetupPage1());
        }

        protected override void OnFormClosing(System.Windows.Forms.FormClosingEventArgs e)
        {
            MachineStuff.Settings = null;

            if (_currentPage != null)
            {
                Logger.LogDebug(_currentPage.Name + " closing.");
                _currentPage.OnPageClosing();
            }

            base.OnFormClosing(e);
        }

        internal SettingsFormPage GetCurrentPage()
        {
            return _currentPage;
        }

        internal void SetControlPage(SettingsFormPage page)
        {
            SuspendLayout();
            SettingsFormPage oldPage = _currentPage;
            if (oldPage != null)
            {
                oldPage.NextPage -= PageNextPage;
                oldPage.OnPageClosing();
                contentPanel.Controls.Remove(oldPage);
            }

            if (page != null)
            {
                Logger.LogDebug("GOING TO NEXT PAGE: " + page.Name);
                page.NextPage += PageNextPage;
                page.Dock = DockStyle.Fill;
                page.ApplyTheme(ThemeManager.Current);
                contentPanel.Controls.Add(page);
                page.Visible = true;
                _header.Step = page.WizardStepIndex;
            }

            _currentPage = page;
            ResumeLayout(true);

            if (oldPage != null)
            {
                // Dispose after the current event handler (which may live inside the old page) has unwound.
                if (IsHandleCreated && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke(new MethodInvoker(oldPage.Dispose));
                    }
                    catch (InvalidOperationException)
                    {
                        oldPage.Dispose();
                    }
                }
                else
                {
                    oldPage.Dispose();
                }
            }

            if (page == null)
            {
                Close();
            }
        }

        private void PageNextPage(object sender, PageEventArgs e)
        {
            SetControlPage(e.Page);
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new MethodInvoker(ApplyCurrentTheme));
                }
                catch (InvalidOperationException)
                {
                    // Form is closing.
                }

                return;
            }

            ApplyCurrentTheme();
        }

        private void ApplyCurrentTheme()
        {
            if (IsDisposed)
            {
                return;
            }

            ThemePalette palette = ThemeManager.Current;
            ThemeManager.ApplyFormChrome(this);
            contentPanel.BackColor = palette.WindowBg;
            _header.ApplyTheme(palette);
            _currentPage?.ApplyTheme(palette);
            Invalidate(true);
        }

        private string lastMessage = string.Empty;
        private static readonly string[] Separator = new string[] { "\r\n" };

        internal void ShowTip(ToolTipIcon icon, string msg, int durationInMilliseconds)
        {
            int x = 0;
            string text = msg + $"\r\n {(lastMessage.Equals(msg, StringComparison.OrdinalIgnoreCase) ? string.Empty : $"\r\n上一条消息/错误：{lastMessage}")} ";
            lastMessage = msg;
            int lines = text.Split(Separator, StringSplitOptions.None).Length;
            int y = Math.Max(0, ClientSize.Height - (lines * 18) - 60);

            toolTipManual.Hide(this);

            toolTipManual.ToolTipIcon = icon;
            toolTipManual.Show(text, this, x, y, durationInMilliseconds);
        }

        /// <summary>Unified brand header with the three-step progress pills.</summary>
        private sealed class WizardHeader : System.Windows.Forms.Control, IThemeAware
        {
            private static readonly string[] StepTitles = { "选择方式", "验证码 / 连接", "完成" };

            private ThemePalette _palette = ThemeManager.Current;
            private int _step = 1;

            internal WizardHeader()
            {
                SetStyle(
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
                TabStop = false;
                Dock = DockStyle.Top;
                Height = 88;
            }

            internal int Step
            {
                get => _step;
                set
                {
                    int normalized = Math.Clamp(value, 1, StepTitles.Length);
                    if (_step != normalized)
                    {
                        _step = normalized;
                        Invalidate();
                    }
                }
            }

            public void ApplyTheme(ThemePalette palette)
            {
                _palette = palette ?? ThemeManager.Current;
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                using var brush = new SolidBrush(_palette.SidebarBg);
                e.Graphics.FillRectangle(brush, ClientRectangle);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                ThemePalette p = _palette;
                Graphics g = e.Graphics;
                float s = DeviceDpi / 96f;
                float rowH = Height / 2f;
                float marginX = 24f * s;

                SmoothingMode prevSmoothing = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                try
                {
                    // Row 1: brand tile + title + step counter.
                    float tile = 22f * s;
                    DwbIconFactory.DrawInfinityAppTile(g, new RectangleF(marginX, (rowH - tile) / 2f, tile, tile));

                    using (Font titleFont = ThemePalette.CreateUiFont(10f, FontStyle.Bold))
                    using (Font counterFont = ThemePalette.CreateUiFont(8.75f))
                    {
                        int textX = (int)Math.Round(marginX + tile + (10f * s));
                        var titleRect = new Rectangle(textX, 0, Math.Max(0, (int)(Width * 0.6f)), (int)Math.Round(rowH));
                        TextRenderer.DrawText(
                            g,
                            "桌无界 · 快速配对向导",
                            titleFont,
                            titleRect,
                            p.Text,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                        int counterW = (int)Math.Round(120f * s);
                        var counterRect = new Rectangle(Width - (int)Math.Round(marginX) - counterW, 0, counterW, (int)Math.Round(rowH));
                        TextRenderer.DrawText(
                            g,
                            $"步骤 {_step} / {StepTitles.Length}",
                            counterFont,
                            counterRect,
                            p.MutedText,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }

                    // Row 2: three progress pills.
                    float gap = 10f * s;
                    float totalW = Width - (marginX * 2f);
                    float pillW = (totalW - (gap * (StepTitles.Length - 1))) / StepTitles.Length;
                    float pillH = 28f * s;
                    float pillY = rowH + ((rowH - pillH) / 2f) - (2f * s);

                    using Font pillFont = ThemePalette.CreateUiFont(9f);
                    using Font pillActiveFont = ThemePalette.CreateUiFont(9f, FontStyle.Bold);
                    using Font numberFont = ThemePalette.CreateUiFont(7.75f, FontStyle.Bold);

                    for (int i = 0; i < StepTitles.Length; i++)
                    {
                        int stepNumber = i + 1;
                        bool done = stepNumber < _step;
                        bool active = stepNumber == _step;

                        Color fill = active ? p.Accent : (done ? p.SuccessBg : p.CardSubBg);
                        Color textColor = active ? p.AccentFore : (done ? p.Success : p.MutedText);
                        Color circleFill = active ? p.AccentFore : (done ? p.Success : p.Border);
                        Color numberColor = active ? p.Accent : p.MutedText;

                        var pill = new RectangleF(marginX + (i * (pillW + gap)), pillY, pillW, pillH);
                        using (GraphicsPath path = FluentGraphics.CreateRoundedRect(pill, pillH / 2f))
                        using (var fillBrush = new SolidBrush(fill))
                        {
                            g.FillPath(fillBrush, path);
                        }

                        float d = 18f * s;
                        var circle = new RectangleF(pill.X + (8f * s), pill.Y + ((pillH - d) / 2f), d, d);
                        using (var circleBrush = new SolidBrush(circleFill))
                        {
                            g.FillEllipse(circleBrush, circle);
                        }

                        if (done)
                        {
                            using var checkPen = new Pen(p.SuccessBg, Math.Max(1.5f, 1.75f * s))
                            {
                                StartCap = LineCap.Round,
                                EndCap = LineCap.Round,
                                LineJoin = LineJoin.Round,
                            };
                            g.DrawLines(
                                checkPen,
                                new[]
                                {
                                    new PointF(circle.X + (d * 0.27f), circle.Y + (d * 0.52f)),
                                    new PointF(circle.X + (d * 0.44f), circle.Y + (d * 0.68f)),
                                    new PointF(circle.X + (d * 0.74f), circle.Y + (d * 0.34f)),
                                });
                        }
                        else
                        {
                            TextRenderer.DrawText(
                                g,
                                stepNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                numberFont,
                                Rectangle.Round(circle),
                                numberColor,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                        }

                        int labelX = (int)Math.Round(circle.Right + (6f * s));
                        var labelRect = new Rectangle(labelX, (int)Math.Round(pill.Y), Math.Max(0, (int)Math.Round(pill.Right - labelX - (8f * s))), (int)Math.Round(pillH));
                        TextRenderer.DrawText(
                            g,
                            StepTitles[i],
                            active ? pillActiveFont : pillFont,
                            labelRect,
                            textColor,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }

                    using var linePen = new Pen(p.Border, 1f);
                    g.DrawLine(linePen, 0, Height - 1, Width, Height - 1);
                }
                finally
                {
                    g.SmoothingMode = prevSmoothing;
                }
            }
        }
    }
}
