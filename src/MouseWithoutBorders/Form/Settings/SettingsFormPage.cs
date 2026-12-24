// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Form.Settings;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    /// <summary>Semantic colour role of a themed wizard label.</summary>
    public enum WizardLabelRole
    {
        Text,
        Muted,
        Accent,
        Success,
        Warn,
        Error,
    }

    /// <summary>Semantic kind of a tinted wizard status banner.</summary>
    public enum WizardBannerKind
    {
        Neutral,
        Info,
        Success,
        Warn,
        Error,
    }

    public partial class SettingsFormPage : UserControl, IThemeAware
    {
        private readonly List<Font> _ownedFonts = new List<Font>();
        private readonly Dictionary<Label, WizardLabelRole> _labelRoles = new Dictionary<Label, WizardLabelRole>();
        private readonly Dictionary<FluentCard, BannerBinding> _banners = new Dictionary<FluentCard, BannerBinding>();
        private readonly List<Panel> _dividers = new List<Panel>();
        private ThemePalette _palette = ThemeManager.Current;

        public event EventHandler<PageEventArgs> NextPage;

        /// <summary>Gets the 1-based wizard step (1 = choose method, 2 = verify / connect, 3 = done).</summary>
        internal virtual int WizardStepIndex => 1;

        protected bool BackButtonVisible
        {
            get => BackButton.Visible;
            set => BackButton.Visible = value;
        }

        internal ThemePalette Palette => _palette;

        internal float UiScale => (DeviceDpi > 0 ? DeviceDpi : 96) / 96f;

        internal int S(int value)
        {
            return (int)Math.Round(value * UiScale);
        }

        internal Size S(Size size)
        {
            return new Size(S(size.Width), S(size.Height));
        }

        internal Rectangle S(Rectangle bounds)
        {
            return new Rectangle(S(bounds.X), S(bounds.Y), S(bounds.Width), S(bounds.Height));
        }

        public SettingsFormPage()
        {
            InitializeComponent();
        }

        public virtual void OnPageClosing()
        {
        }

        void IThemeAware.ApplyTheme(ThemePalette palette)
        {
            ApplyTheme(palette);
        }

        internal virtual void ApplyTheme(ThemePalette palette)
        {
            _palette = palette ?? ThemeManager.Current;
            BackColor = _palette.WindowBg;
            ForeColor = _palette.Text;

            foreach (System.Windows.Forms.Control child in Controls)
            {
                ThemeManager.ApplyThemeRecursive(child, _palette);
            }

            foreach (KeyValuePair<Label, WizardLabelRole> item in _labelRoles)
            {
                item.Key.ForeColor = ResolveRoleColor(_palette, item.Value);
            }

            foreach (Panel divider in _dividers)
            {
                divider.BackColor = _palette.Separator;
            }

            foreach (KeyValuePair<FluentCard, BannerBinding> item in _banners)
            {
                ApplyBanner(item.Key, item.Value.Label, item.Value.Kind, _palette);
            }

            Invalidate(true);
        }

        internal virtual void ApplyLanguage()
        {
            BackButton.Text = Loc.T("返回", "Back");
        }

        protected void SendNextPage(SettingsFormPage page)
        {
            NextPage?.Invoke(this, new PageEventArgs(page));
        }

        protected virtual SettingsFormPage CreateBackPage()
        {
            return null;
        }

        protected string GetSecureKey()
        {
            return Setting.Values.PairingKeyDisplayText;
        }

        private void BackButton_Click(object sender, EventArgs e)
        {
            SendNextPage(CreateBackPage());
        }

        // ------------------------------------------------------------------
        // Small factory helpers shared by every wizard page (96-dpi design units).
        // ------------------------------------------------------------------
        internal static Color ResolveRoleColor(ThemePalette p, WizardLabelRole role)
        {
            return role switch
            {
                WizardLabelRole.Muted => p.MutedText,
                WizardLabelRole.Accent => p.Accent,
                WizardLabelRole.Success => p.Success,
                WizardLabelRole.Warn => p.Warn,
                WizardLabelRole.Error => p.Error,
                _ => p.Text,
            };
        }

        internal Font UiFont(float sizePt, FontStyle style = FontStyle.Regular)
        {
            Font font = ThemePalette.CreateUiFont(sizePt, style);
            _ownedFonts.Add(font);
            return font;
        }

        internal Font MonoFont(float sizePt, FontStyle style = FontStyle.Regular)
        {
            Font font = ThemePalette.CreateMonoFont(sizePt, style);
            _ownedFonts.Add(font);
            return font;
        }

        internal Label MakeLabel(
            string text,
            float sizePt,
            FontStyle style,
            Rectangle bounds,
            ContentAlignment align = ContentAlignment.TopLeft,
            WizardLabelRole role = WizardLabelRole.Text,
            bool mono = false,
            AnchorStyles anchor = AnchorStyles.Top | AnchorStyles.Left,
            System.Windows.Forms.Control parent = null)
        {
            var label = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                Bounds = S(bounds),
                Anchor = anchor,
                Font = mono ? MonoFont(sizePt, style) : UiFont(sizePt, style),
                Text = text ?? string.Empty,
                TextAlign = align,
                UseMnemonic = false,
            };

            (parent ?? this).Controls.Add(label);
            SetLabelRole(label, role);
            return label;
        }

        internal void SetLabelRole(Label label, WizardLabelRole role)
        {
            _labelRoles[label] = role;
            label.ForeColor = ResolveRoleColor(_palette, role);
        }

        internal FluentCard MakeCard(Rectangle bounds, bool subSurface = true, float cornerRadius = 10f, AnchorStyles anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, System.Windows.Forms.Control parent = null)
        {
            var card = new FluentCard
            {
                Bounds = S(bounds),
                Anchor = anchor,
                UseSubSurface = subSurface,
                CornerRadius = cornerRadius,
            };

            (parent ?? this).Controls.Add(card);
            return card;
        }

        internal FluentButton MakeButton(
            string text,
            FluentButtonVariant variant,
            Rectangle bounds,
            EventHandler onClick = null,
            AnchorStyles anchor = AnchorStyles.Top | AnchorStyles.Left,
            float fontSizePt = 0f,
            FontStyle fontStyle = FontStyle.Regular,
            System.Windows.Forms.Control parent = null)
        {
            var button = new FluentButton
            {
                Text = text,
                Variant = variant,
                Bounds = S(bounds),
                Anchor = anchor,
            };

            if (fontSizePt > 0f)
            {
                button.Font = UiFont(fontSizePt, fontStyle);
            }

            if (onClick != null)
            {
                button.Click += onClick;
            }

            (parent ?? this).Controls.Add(button);
            return button;
        }

        internal FluentTextBox MakeTextBox(
            Rectangle bounds,
            float sizePt = 10f,
            bool mono = false,
            FontStyle style = FontStyle.Regular,
            bool readOnly = false,
            AnchorStyles anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            System.Windows.Forms.Control parent = null)
        {
            var box = new FluentTextBox
            {
                Bounds = S(bounds),
                Anchor = anchor,
                Font = mono ? MonoFont(sizePt, style) : UiFont(sizePt, style),
            };

            if (readOnly)
            {
                box.ReadOnly = true;
            }

            (parent ?? this).Controls.Add(box);
            return box;
        }

        internal Panel MakeDivider(Rectangle bounds, System.Windows.Forms.Control parent = null)
        {
            var divider = new Panel
            {
                Bounds = S(bounds),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = _palette.Separator,
                TabStop = false,
            };

            _dividers.Add(divider);
            (parent ?? this).Controls.Add(divider);
            return divider;
        }

        /// <summary>Tints <paramref name="card"/> and recolours <paramref name="label"/> to match the banner kind.</summary>
        internal void SetBanner(FluentCard card, Label label, WizardBannerKind kind)
        {
            _labelRoles.Remove(label);
            _banners[card] = new BannerBinding { Label = label, Kind = kind };
            ApplyBanner(card, label, kind, _palette);
        }

        private static void ApplyBanner(FluentCard card, Label label, WizardBannerKind kind, ThemePalette p)
        {
            switch (kind)
            {
                case WizardBannerKind.Info:
                    card.CustomBackColor = p.AccentSoft;
                    card.CustomBorderColor = p.Border;
                    label.ForeColor = p.Text;
                    break;
                case WizardBannerKind.Success:
                    card.CustomBackColor = p.SuccessBg;
                    card.CustomBorderColor = p.Success;
                    label.ForeColor = p.Success;
                    break;
                case WizardBannerKind.Warn:
                    card.CustomBackColor = p.WarnBg;
                    card.CustomBorderColor = p.WarnBorder;
                    label.ForeColor = p.Warn;
                    break;
                case WizardBannerKind.Error:
                    card.CustomBackColor = p.ErrorBg;
                    card.CustomBorderColor = p.ErrorBorder;
                    label.ForeColor = p.Error;
                    break;
                default:
                    card.CustomBackColor = null;
                    card.CustomBorderColor = null;
                    label.ForeColor = p.Text;
                    break;
            }

            card.Invalidate();
        }

        private sealed class BannerBinding
        {
            internal Label Label { get; set; }

            internal WizardBannerKind Kind { get; set; }
        }
    }

    /// <summary>Large painted success check-mark circle used on the final wizard pages.</summary>
    internal sealed class WizardSuccessBadge : System.Windows.Forms.Control, IThemeAware
    {
        private ThemePalette _palette = ThemeManager.Current;

        internal WizardSuccessBadge()
        {
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            TabStop = false;
            Size = new Size(96, 96);
        }

        public void ApplyTheme(ThemePalette palette)
        {
            _palette = palette ?? ThemeManager.Current;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color bg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : _palette.WindowBg;
            e.Graphics.Clear(bg);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            float s = DeviceDpi / 96f;
            float d = Math.Min(Width, Height) - (6f * s);
            if (d <= 0f)
            {
                return;
            }

            var circle = new RectangleF((Width - d) / 2f, (Height - d) / 2f, d, d);
            SmoothingMode prev = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using (var fill = new SolidBrush(_palette.SuccessBg))
                {
                    e.Graphics.FillEllipse(fill, circle);
                }

                using (var ring = new Pen(_palette.Success, 2.5f * s))
                {
                    e.Graphics.DrawEllipse(ring, circle);
                }

                using var check = new Pen(_palette.Success, 5f * s)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };

                var points = new[]
                {
                    new PointF(circle.X + (circle.Width * 0.28f), circle.Y + (circle.Height * 0.53f)),
                    new PointF(circle.X + (circle.Width * 0.44f), circle.Y + (circle.Height * 0.68f)),
                    new PointF(circle.X + (circle.Width * 0.72f), circle.Y + (circle.Height * 0.36f)),
                };
                e.Graphics.DrawLines(check, points);
            }
            finally
            {
                e.Graphics.SmoothingMode = prev;
            }
        }
    }
}
