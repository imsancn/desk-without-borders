// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace MouseWithoutBorders
{
    public partial class SetupPage2aa : SetupPage2a
    {
        public SetupPage2aa()
            : base(restorePreviousInput: false)
        {
            InitializeComponent();
            ConfigureHeader(
                "客户端连接服务端",
                "请在服务端电脑上打开桌无界并选择「显示本机密钥」，然后将安全密钥与电脑名称填入下方。\r\n提示：如果电脑名称无法解析，可直接填写服务端显示的局域网 IP 地址。",
                WizardBannerKind.Info,
                "连接服务端");
        }
    }
}
