// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

// <summary>
//     About box.
// </summary>
// <history>
//     2008 created by Truong Do (ductdo).
//     2009-... modified by Truong Do (TruongDo).
//     2023- Included in PowerToys.
// </history>
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    internal partial class FrmAbout : System.Windows.Forms.Form, IDisposable
    {
        private readonly List<Font> _ownedFonts = new();
        private Icon _ownedIcon;

        internal FrmAbout()
        {
            InitializeComponent();
            ApplyLanguage();
            InitializeFluentStyle();
        }

        private void ApplyLanguage()
        {
            Text = Loc.T("关于 桌无界", "About Desk without Borders");
            labelProductName.Text = Loc.AppFullTitle;
            labelVersion.Text = Loc.F("版本 v{0}", "Version v{0}", Application.ProductVersion);
            labelAuthor.Text = Loc.T("作者 / 维护者：imsancn", "Author / Maintainer: imsancn");
            labelContributorsTitle.Text = Loc.T("贡献者与说明", "Contributors & Notes");
            labelCopyright.Text = Loc.T(
                "基于 Microsoft PowerToys Mouse without Borders 独立演进 (GPL-3.0 开源协议)",
                "Independently evolved from Microsoft PowerToys Mouse without Borders (GPL-3.0)");
            labelCompanyName.Text = Loc.T(
                "原作者: Truong Do (Đỗ Đức Trường) | 桌无界维护: imsancn",
                "Original author: Truong Do (Đỗ Đức Trường) | Desk without Borders maintainer: imsancn");
            okButton.Text = Loc.T("确定", "OK");

            textBoxContributors.Text = Loc.T(
                "* 桌无界 (Desk without Borders) 作者 / 维护者: imsancn (https://github.com/imsancn/desk-without-borders)\r\n\r\n",
                "* Desk without Borders Author / Maintainer: imsancn (https://github.com/imsancn/desk-without-borders)\r\n\r\n");
            textBoxContributors.Text += "* Microsoft Garage: Quinn Hawkins, Michael Low, Joe Coplen, Nino Yuniardi, Gwyneth Marshall, David Andrews, Karen Luecking";
            textBoxContributors.Text += "\r\n* Peter Hauge\t\t- Visual Studio";
            textBoxContributors.Text += "\r\n* Bruce Dawson\t\t- Windows Fundamentals";
            textBoxContributors.Text += "\r\n* Alan Myrvold\t\t- Office Security";
            textBoxContributors.Text += "\r\n* Adrian Garside\t\t- WEX";
            textBoxContributors.Text += "\r\n* Scott Bradner\t\t- Surface";
            textBoxContributors.Text += "\r\n* Aleks Gershaft\t\t- Windows Azure";
            textBoxContributors.Text += "\r\n* Chinh Huynh\t\t- Windows Azure";
            textBoxContributors.Text += "\r\n* Long Nguyen\t\t- Data Center";
            textBoxContributors.Text += "\r\n* Triet Le\t\t\t- Cloud Engineering";
            textBoxContributors.Text += "\r\n* Luke Schoen\t\t- Excel";
            textBoxContributors.Text += "\r\n* Bao Nguyen\t\t- Bing";
            textBoxContributors.Text += "\r\n* Ross Nichols\t\t- Windows";
            textBoxContributors.Text += "\r\n* Ryan Baltazar\t\t- Windows";
            textBoxContributors.Text += "\r\n* Ed Essey\t\t- The Garage";
            textBoxContributors.Text += "\r\n* Mario Madden\t\t- The Garage";
            textBoxContributors.Text += "\r\n* Karthick Mahalingam\t- ACE";
            textBoxContributors.Text += "\r\n* Pooja Kamra\t\t- ACE";
            textBoxContributors.Text += "\r\n* Justin White\t\t- SA";
            textBoxContributors.Text += "\r\n* Chris Ransom\t\t- SA";
            textBoxContributors.Text += "\r\n* Mike Ricks\t\t- Red Team";
            textBoxContributors.Text += "\r\n* Randy Santossio\t\t- Surface";
            textBoxContributors.Text += "\r\n* Ashish Sen Jaswal\t\t- Device Health";
            textBoxContributors.Text += "\r\n* Zoltan Harmath\t\t- Security Tools";
            textBoxContributors.Text += "\r\n* Luciano Krigun\t\t- Security Products";
            textBoxContributors.Text += "\r\n* Jo Hemmerlein\t\t- Red Team";
            textBoxContributors.Text += "\r\n* Chris Johnson\t\t- Surface Hub";
            textBoxContributors.Text += "\r\n* Loren Ponten\t\t- Surface Hub";
            textBoxContributors.Text += "\r\n* Paul Schmitt\t\t- WWL";

            textBoxContributors.Text += Loc.T(
                "\r\n\r\n* 感谢微软开源社区与所有用户！\r\n* 协议说明：使用最新 AES-GCM 加密认证协议，与旧版 Garage 2.2.1.327 不互通。",
                "\r\n\r\n* Thanks to the Microsoft open-source community and all users!\r\n* Protocol note: Uses modern AES-GCM authenticated encryption and is not compatible with legacy Garage 2.2.1.327.");
        }

        private void LanguageManager_LanguageChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new System.Windows.Forms.MethodInvoker(ApplyLanguage));
                }
                catch (InvalidOperationException)
                {
                }

                return;
            }

            ApplyLanguage();
        }

        private Font Own(Font font)
        {
            _ownedFonts.Add(font);
            return font;
        }

        private void InitializeFluentStyle()
        {
            try
            {
                _ownedIcon = DwbIconFactory.CreateAppIcon();
                Icon = _ownedIcon;
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }

            Font = Own(ThemePalette.CreateUiFont(9.5F));
            labelProductName.Font = Own(ThemePalette.CreateUiFont(14F, FontStyle.Bold));
            labelVersion.Font = Own(ThemePalette.CreateUiFont(9.5F));
            labelAuthor.Font = Own(ThemePalette.CreateUiFont(9.5F));
            linkRepo.Font = Own(ThemePalette.CreateUiFont(9.5F));
            labelContributorsTitle.Font = Own(ThemePalette.CreateUiFont(10.5F, FontStyle.Bold));
            labelCopyright.Font = Own(ThemePalette.CreateUiFont(8.75F));
            labelCompanyName.Font = Own(ThemePalette.CreateUiFont(8.75F));
            textBoxContributors.Font = Own(ThemePalette.CreateUiFont(9F));
            okButton.Font = Own(ThemePalette.CreateUiFont(10F, FontStyle.Bold));

            ThemeManager.ApplyFormChrome(this);
            ApplyThemeColors();
            ThemeManager.ApplyThemeRecursive(this);
            ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
            LanguageManager.LanguageChanged += LanguageManager_LanguageChanged;
        }

        private void ApplyThemeColors()
        {
            ThemePalette palette = ThemeManager.Current;
            labelProductName.ForeColor = palette.Text;
            labelVersion.ForeColor = palette.MutedText;
            labelAuthor.ForeColor = palette.Text;
            linkRepo.LinkColor = palette.Accent;
            linkRepo.VisitedLinkColor = palette.Accent;
            linkRepo.ActiveLinkColor = palette.AccentHover;
            labelContributorsTitle.ForeColor = palette.Text;
            labelCopyright.ForeColor = palette.MutedText;
            labelCompanyName.ForeColor = palette.MutedText;
        }

        private void ThemeManager_ThemeChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new System.Windows.Forms.MethodInvoker(ApplyCurrentTheme));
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

            ThemeManager.ApplyFormChrome(this);
            ApplyThemeColors();
            ThemeManager.ApplyThemeRecursive(this);
            Invalidate(true);
        }

        private void DisposeFluentResources()
        {
            ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
            LanguageManager.LanguageChanged -= LanguageManager_LanguageChanged;

            // Fonts / icon are released once the controls using them are gone (see base.Dispose ordering in Designer).
            _ownedIcon?.Dispose();
            _ownedIcon = null;
            foreach (Font font in _ownedFonts)
            {
                font.Dispose();
            }

            _ownedFonts.Clear();
        }

        private void LinkRepo_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            try
            {
                _ = Process.Start(new ProcessStartInfo("https://github.com/imsancn/desk-without-borders") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        internal static string AssemblyTitle
        {
            get
            {
                object[] attributes = Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(AssemblyTitleAttribute), false);
                if (attributes.Length > 0)
                {
                    AssemblyTitleAttribute titleAttribute = (AssemblyTitleAttribute)attributes[0];
                    if (titleAttribute.Title != null && titleAttribute.Title.Length > 0)
                    {
                        return titleAttribute.Title;
                    }
                }

                return System.IO.Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location);
            }
        }

        internal static string AssemblyVersion => Assembly.GetExecutingAssembly().GetName().Version.ToString();

        internal static string AssemblyDescription
        {
            get
            {
                object[] attributes = Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(AssemblyDescriptionAttribute), false);
                return attributes.Length == 0 ? string.Empty : ((AssemblyDescriptionAttribute)attributes[0]).Description;
            }
        }

        internal static string AssemblyProduct
        {
            get
            {
                object[] attributes = Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(AssemblyProductAttribute), false);
                return attributes.Length == 0 ? string.Empty : ((AssemblyProductAttribute)attributes[0]).Product;
            }
        }

        internal static string AssemblyCopyright
        {
            get
            {
                object[] attributes = Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(AssemblyCopyrightAttribute), false);
                return attributes.Length == 0 ? string.Empty : ((AssemblyCopyrightAttribute)attributes[0]).Copyright;
            }
        }

        internal static string AssemblyCompany
        {
            get
            {
                object[] attributes = Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(AssemblyCompanyAttribute), false);
                return attributes.Length == 0 ? string.Empty : ((AssemblyCompanyAttribute)attributes[0]).Company;
            }
        }

        private void FrmAbout_FormClosed(object sender, FormClosedEventArgs e)
        {
            Common.AboutForm = null;
        }

        /// <summary>
        /// Hero card: paints the 56x56 infinity app tile and the rounded feature pills.
        /// </summary>
        internal sealed class AboutHeroCard : FluentCard
        {
            private static readonly string[] PillTexts =
            {
                "ECDH P-256 + HKDF",
                "AES-256-GCM",
                "PBKDF2-SHA512 (100k)",
                "GPL-3.0 License",
            };

            private readonly Font _pillFont = ThemePalette.CreateUiFont(8.5F, FontStyle.Bold);

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);

                ThemePalette palette = ThemeManager.Current;
                Graphics g = e.Graphics;
                float s = DeviceDpi / 96F;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                DwbIconFactory.DrawInfinityAppTile(g, new RectangleF(20F * s, 20F * s, 56F * s, 56F * s));

                float margin = 20F * s;
                float h = 24F * s;
                float gap = 8F * s;
                float x = margin;
                float y = 138F * s;
                float maxX = Width - margin;

                for (int i = 0; i < PillTexts.Length; i++)
                {
                    string text = PillTexts[i];
                    Size ts = TextRenderer.MeasureText(g, text, _pillFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    float w = ts.Width + (24F * s);
                    if (x + w > maxX && x > margin)
                    {
                        x = margin;
                        y += h + gap;
                    }

                    bool isLicense = i == PillTexts.Length - 1;
                    Color fill = isLicense ? palette.SuccessBg : palette.AccentSoft;
                    Color fore = isLicense ? palette.Success : palette.Accent;
                    var rect = new RectangleF(x, y, w, h);
                    using (GraphicsPath path = RoundedPill(rect))
                    using (var brush = new SolidBrush(fill))
                    {
                        g.FillPath(brush, path);
                    }

                    TextRenderer.DrawText(
                        g,
                        text,
                        _pillFont,
                        Rectangle.Round(rect),
                        fore,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                    x += w + gap;
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _pillFont.Dispose();
                }

                base.Dispose(disposing);
            }

            private static GraphicsPath RoundedPill(RectangleF r)
            {
                float d = r.Height;
                var path = new GraphicsPath();
                path.AddArc(r.X, r.Y, d, d, 90, 180);
                path.AddArc(r.Right - d, r.Y, d, d, 270, 180);
                path.CloseFigure();
                return path;
            }
        }
    }
}
