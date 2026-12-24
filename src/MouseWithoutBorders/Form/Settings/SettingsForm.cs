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
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    public partial class SettingsForm : System.Windows.Forms.Form
    {
        private SettingsFormPage _currentPage;
        private FluentToast _toast;

        public SettingsForm()
        {
            InitializeComponent();

            ThemeManager.ApplyFormChrome(this);
            ThemeManager.ThemeChanged += OnThemeChanged;
            LanguageManager.LanguageChanged += OnLanguageChanged;

            Text = Loc.T("桌无界 - 快速配对向导", "DWB - Quick Pairing Wizard");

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
                page.ApplyLanguage();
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

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new MethodInvoker(ApplyCurrentLanguage));
                }
                catch (InvalidOperationException)
                {
                    // Form is closing.
                }

                return;
            }

            ApplyCurrentLanguage();
        }

        private void ApplyCurrentLanguage()
        {
            if (IsDisposed)
            {
                return;
            }

            Text = Loc.T("桌无界 - 快速配对向导", "DWB - Quick Pairing Wizard");
            _header.Invalidate();
            _currentPage?.ApplyLanguage();
            Invalidate(true);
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
            _toast?.ApplyTheme(palette);
            Invalidate(true);
        }

        internal void ShowTip(ToolTipIcon icon, string msg, int durationInMilliseconds)
        {
            if (IsDisposed || string.IsNullOrWhiteSpace(msg))
            {
                return;
            }

            _toast ??= new FluentToast(this, contentPanel);
            _toast.ShowMessage(icon, msg.Trim(), durationInMilliseconds);
        }

        /// <summary>Unified brand header with the three-step progress pills.</summary>
        private sealed class WizardHeader : System.Windows.Forms.Control, IThemeAware
        {
            private ThemePalette _palette = ThemeManager.Current;
            private int _step = 1;
            private RectangleF _langPillRect;
            private bool _langHovered;

            private static string[] GetStepTitles() => new[]
            {
                Loc.T("选择方式", "Method"),
                Loc.T("验证码 / 连接", "Verify / Connect"),
                Loc.T("完成", "Finish"),
            };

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
                    int normalized = Math.Clamp(value, 1, 3);
                    if (_step != normalized)
                    {
                        _step = normalized;
                        Invalidate();
                    }
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                bool hovered = _langPillRect.Contains(e.Location);
                if (hovered != _langHovered)
                {
                    _langHovered = hovered;
                    Cursor = hovered ? Cursors.Hand : Cursors.Default;
                    Invalidate();
                }
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (_langHovered)
                {
                    _langHovered = false;
                    Cursor = Cursors.Default;
                    Invalidate();
                }
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                if (e.Button == MouseButtons.Left && _langPillRect.Contains(e.Location))
                {
                    AppLanguage next = LanguageManager.IsEnglish ? AppLanguage.ZhCn : AppLanguage.EnUs;
                    LanguageManager.SetLanguage(next, persist: true);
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
                    string[] stepTitles = GetStepTitles();

                    // Row 1: brand tile + title + language toggle pill + step counter.
                    float tile = 22f * s;
                    DwbIconFactory.DrawInfinityAppTile(g, new RectangleF(marginX, (rowH - tile) / 2f, tile, tile));

                    using (Font titleFont = ThemePalette.CreateUiFont(10f, FontStyle.Bold))
                    using (Font counterFont = ThemePalette.CreateUiFont(8.75f))
                    using (Font langFont = ThemePalette.CreateUiFont(7.75f, FontStyle.Bold))
                    {
                        int textX = (int)Math.Round(marginX + tile + (10f * s));
                        var titleRect = new Rectangle(textX, 0, Math.Max(0, (int)(Width * 0.52f)), (int)Math.Round(rowH));
                        TextRenderer.DrawText(
                            g,
                            Loc.T("桌无界 · 快速配对向导", "DWB · Quick Pairing Wizard"),
                            titleFont,
                            titleRect,
                            p.Text,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                        string counterText = Loc.F("步骤 {0} / {1}", "Step {0} / {1}", _step, stepTitles.Length);
                        int counterW = TextRenderer.MeasureText(counterText, counterFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + (int)Math.Round(4f * s);
                        var counterRect = new Rectangle(Width - (int)Math.Round(marginX) - counterW, 0, counterW, (int)Math.Round(rowH));
                        TextRenderer.DrawText(
                            g,
                            counterText,
                            counterFont,
                            counterRect,
                            p.MutedText,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                        string langText = LanguageManager.IsEnglish ? "中文" : "EN";
                        float pillLangW = Math.Max(42f * s, TextRenderer.MeasureText(langText, langFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + (16f * s));
                        float pillLangH = 22f * s;
                        _langPillRect = new RectangleF(counterRect.Left - (10f * s) - pillLangW, (rowH - pillLangH) / 2f, pillLangW, pillLangH);
                        using (GraphicsPath langPath = FluentGraphics.CreateRoundedRect(_langPillRect, pillLangH / 2f))
                        using (var langFill = new SolidBrush(_langHovered ? p.HoverBg : p.CardSubBg))
                        using (var langBorder = new Pen(_langHovered ? p.Accent : p.Border, 1f))
                        {
                            g.FillPath(langFill, langPath);
                            g.DrawPath(langBorder, langPath);
                        }

                        TextRenderer.DrawText(
                            g,
                            langText,
                            langFont,
                            Rectangle.Round(_langPillRect),
                            _langHovered ? p.Accent : p.Text,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }

                    // Row 2: three progress pills.
                    float gap = 10f * s;
                    float totalW = Width - (marginX * 2f);
                    float pillW = (totalW - (gap * (stepTitles.Length - 1))) / stepTitles.Length;
                    float pillH = 28f * s;
                    float pillY = rowH + ((rowH - pillH) / 2f) - (2f * s);

                    using Font pillFont = ThemePalette.CreateUiFont(9f);
                    using Font pillActiveFont = ThemePalette.CreateUiFont(9f, FontStyle.Bold);
                    using Font numberFont = ThemePalette.CreateUiFont(7.75f, FontStyle.Bold);

                    for (int i = 0; i < stepTitles.Length; i++)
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
                            stepTitles[i],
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
