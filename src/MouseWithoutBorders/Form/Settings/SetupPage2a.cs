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
using MouseWithoutBorders.Localization;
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

        internal override void ApplyLanguage()
        {
            base.ApplyLanguage();
            keyCaptionLabel.Text = Loc.T("安全密钥（区分大小写）", "Security Key (case-sensitive)");
            PasteKeyButton.Text = Loc.T("粘贴密钥", "Paste Key");
            SecurityCodeField.PlaceholderText = Loc.T("粘贴服务端显示的安全密钥", "Paste the security key from the server");
            hostCaptionLabel.Text = Loc.T("服务端电脑名称（或局域网 IP 地址）", "Server PC Name (or LAN IP Address)");
            ComputerNameField.PlaceholderText = Loc.T("例如：DESKTOP-ABC123 或 192.168.1.100", "e.g., DESKTOP-ABC123 or 192.168.1.100");
            hostHintLabel.Text = Loc.T("认证成功后将自动识别并替换为服务端电脑名称", "The server PC name will be resolved automatically after connecting");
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
                KeyHintLabel.Text = Loc.T("请输入服务端显示的 16 位以上安全密钥（输入时可忽略空格）", "Enter the 16+ character key from the server (spaces ignored)");
            }
            else if (!keyValid)
            {
                int remaining = Math.Max(0, 16 - normalizedKey.Length);
                SetLabelRole(KeyHintLabel, WizardLabelRole.Warn);
                KeyHintLabel.Text = remaining > 0
                    ? Loc.F("安全密钥长度不足，还差 {0} 个字符（当前 {1} 位）", "Key too short: {0} more chars needed ({1} entered)", remaining, normalizedKey.Length)
                    : Loc.T("安全密钥格式无效，请确认粘贴的是服务端明文密钥。", "Invalid security key format. Make sure you pasted the plaintext key.");
            }
            else
            {
                SetLabelRole(KeyHintLabel, WizardLabelRole.Success);
                KeyHintLabel.Text = Loc.F("✓ 安全密钥格式有效（{0} 位，区分大小写）", "✓ Valid key format ({0} chars, case-sensitive)", normalizedKey.Length);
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
                Common.ShowToolTip(Loc.T("请输入服务端电脑名称或局域网 IP 地址。", "Please enter the server PC name or LAN IP address."), 10000, ToolTipIcon.Error, false);
                _ = ComputerNameField.Focus();
                return;
            }

            var localName = (Common.MachineName ?? Environment.MachineName).Trim();
            if (targetHost.Equals(localName, StringComparison.OrdinalIgnoreCase))
            {
                Common.ShowToolTip(Loc.T("不能填写本机电脑名称，请填写服务端（另一台电脑）的名称或局域网 IP。", "Cannot enter this PC's name. Enter the other computer's name or LAN IP."), 10000, ToolTipIcon.Warning, false);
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
