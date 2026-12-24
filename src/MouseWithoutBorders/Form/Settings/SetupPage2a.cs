// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Drawing;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    public partial class SetupPage2a : SettingsFormPage
    {
        private static string _securityCode;
        private static string _computerName;

        internal override int WizardStepIndex => 2;

        internal static void ResetFields()
        {
            _securityCode = string.Empty;
            _computerName = string.Empty;
        }

        protected string SecurityCode
        {
            get => _securityCode;
            set
            {
                _securityCode = value;
                SecurityCodeField.Text = value;
            }
        }

        protected string ComputerName
        {
            get => _computerName;
            set
            {
                _computerName = value;
                ComputerNameField.Text = value;
            }
        }

        public SetupPage2a()
            : this(restorePreviousInput: false)
        {
        }

        protected SetupPage2a(bool restorePreviousInput)
        {
            InitializeComponent();
            BackButtonVisible = true;

            if (restorePreviousInput)
            {
                SecurityCodeField.Text = _securityCode ?? string.Empty;
                ComputerNameField.Text = _computerName ?? string.Empty;
            }
            else
            {
                SecurityCodeField.Text = string.Empty;
                ComputerNameField.Text = string.Empty;
            }

            SetLinkButtonState();
        }

        protected void ConfigureHeader(string title, string description, Color descriptionColor, string linkButtonText = null)
        {
            // Map legacy caller colors onto theme-aware banner styles.
            bool looksLikeError = descriptionColor.R > descriptionColor.B + 40;
            ConfigureHeader(title, description, looksLikeError ? WizardBannerKind.Error : WizardBannerKind.Info, linkButtonText);
        }

        protected void ConfigureHeader(string title, string description, WizardBannerKind bannerKind, string linkButtonText = null)
        {
            headerTitleLabel.Text = title;
            headerDescriptionLabel.Text = description;
            SetBanner(messageCard, headerDescriptionLabel, bannerKind);
            if (!string.IsNullOrEmpty(linkButtonText))
            {
                LinkButton.Text = linkButtonText;
            }
        }

        internal override void ApplyTheme(ThemePalette palette)
        {
            base.ApplyTheme(palette);
            SetLinkButtonState();
        }

        protected override SettingsFormPage CreateBackPage()
        {
            return new SetupPage1();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            _ = SecurityCodeField.Focus();
        }

        private void SecurityCodeFieldFieldTextChanged(object sender, EventArgs e)
        {
            SetLinkButtonState();
        }

        private void ComputerNameFieldFieldTextChanged(object sender, EventArgs e)
        {
            SetLinkButtonState();
        }

        private void FieldKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && LinkButton.Enabled)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                LinkButtonClick(sender, EventArgs.Empty);
            }
        }

        private void SetLinkButtonState()
        {
            var normalizedKey = Regex.Replace(SecurityCodeField.Text ?? string.Empty, @"\s+", string.Empty);
            bool keyValid = Encryption.IsKeyValid(normalizedKey, out _);
            bool hostValid = (ComputerNameField.Text ?? string.Empty).Trim().Length > 0;

            LinkButton.Enabled = keyValid && hostValid;

            if (normalizedKey.Length == 0)
            {
                SetLabelRole(KeyHintLabel, WizardLabelRole.Muted);
                KeyHintLabel.Text = "请输入服务端显示的 16 位以上安全密钥（输入时可忽略空格）";
            }
            else if (!keyValid)
            {
                int remaining = Math.Max(0, 16 - normalizedKey.Length);
                SetLabelRole(KeyHintLabel, WizardLabelRole.Warn);
                KeyHintLabel.Text = remaining > 0
                    ? $"安全密钥长度不足，还差 {remaining} 个字符（当前 {normalizedKey.Length} 位）"
                    : "安全密钥格式无效，请确认粘贴的是服务端明文密钥。";
            }
            else
            {
                SetLabelRole(KeyHintLabel, WizardLabelRole.Success);
                KeyHintLabel.Text = $"✓ 安全密钥格式有效（{normalizedKey.Length} 位，区分大小写）";
            }

            if (!string.IsNullOrEmpty(SecurityCodeField.Text))
            {
                _securityCode = SecurityCodeField.Text;
            }

            if (!string.IsNullOrEmpty(ComputerNameField.Text))
            {
                _computerName = ComputerNameField.Text;
            }
        }

        private void PasteKeyButtonClick(object sender, EventArgs e)
        {
            try
            {
                if (System.Windows.Forms.Clipboard.ContainsText())
                {
                    var text = System.Windows.Forms.Clipboard.GetText()?.Trim() ?? string.Empty;
                    SecurityCodeField.Text = Regex.Replace(text, @"\s+", string.Empty);
                }
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }

        private void LinkButtonClick(object sender, EventArgs e)
        {
            var key = Regex.Replace(SecurityCodeField.Text ?? string.Empty, @"\s+", string.Empty);
            if (!Encryption.IsKeyValid(key, out string error))
            {
                Common.ShowToolTip(error, 10000, ToolTipIcon.Error, false);
                _ = SecurityCodeField.Focus();
                return;
            }

            var targetHost = (ComputerNameField.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(targetHost))
            {
                Common.ShowToolTip("请输入服务端电脑名称或局域网 IP 地址。", 10000, ToolTipIcon.Error, false);
                _ = ComputerNameField.Focus();
                return;
            }

            var localName = (Common.MachineName ?? Environment.MachineName).Trim();
            if (targetHost.Equals(localName, StringComparison.OrdinalIgnoreCase))
            {
                Common.ShowToolTip("不能填写本机电脑名称，请填写服务端（另一台电脑）的名称或局域网 IP。", 10000, ToolTipIcon.Warning, false);
                _ = ComputerNameField.Focus();
                return;
            }

            _securityCode = key;
            _computerName = targetHost;

            string matrixTarget = IPAddress.TryParse(targetHost, out _)
                ? targetHost
                : targetHost.ToUpper(CultureInfo.CurrentCulture);

            Setting.Values.PauseInstantSaving = true;
            try
            {
                Setting.Values.MyKey = key;
                Encryption.MyKey = key;
                Encryption.MagicNumber = Encryption.Get24BitHash(key);
                Encryption.GeneratedKey = true;

                MachineStuff.MachineMatrix = new string[MachineStuff.MAX_MACHINE] { matrixTarget, localName, string.Empty, string.Empty };
                MachineStuff.MachinePool.Initialize(MachineStuff.MachineMatrix);
                MachineStuff.UpdateMachinePoolStringSetting();
            }
            finally
            {
                Setting.Values.PauseInstantSaving = false;
            }

            Setting.Values.SaveSettings(synchronous: true);
            SocketStuff.ResetClientDiagnostics();

            SendNextPage(new SetupPage3a(targetHost) { ReturnToSettings = !Setting.Values.FirstRun });
        }
    }
}
