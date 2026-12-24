// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using MouseWithoutBorders.Localization;

namespace MouseWithoutBorders
{
    public partial class SetupPage2ab : SetupPage2a
    {
        private readonly string _customFailureMessage;

        public SetupPage2ab()
            : this(null)
        {
        }

        public SetupPage2ab(string failureMessage)
            : base(restorePreviousInput: true)
        {
            _customFailureMessage = failureMessage;
            InitializeComponent();
            ApplyHeaderLanguage();
        }

        internal override void ApplyLanguage()
        {
            base.ApplyLanguage();
            ApplyHeaderLanguage();
        }

        private void ApplyHeaderLanguage()
        {
            string message = !string.IsNullOrWhiteSpace(_customFailureMessage)
                ? _customFailureMessage
                : Loc.T(
                    "无法连接到服务端。请确认两台电脑处于同一局域网、防火墙已放行端口 15100-15101，且下方密钥（区分大小写）与服务端名称/IP 准确无误。",
                    "Unable to connect to the server. Check that both PCs are on the same LAN, ports 15100-15101 are allowed in the firewall, and the key/host below are exact.");
            ConfigureHeader(
                Loc.T("连接服务端失败", "Connection Failed"),
                message,
                WizardBannerKind.Error,
                Loc.T("重新连接", "Reconnect"));
        }
    }
}
