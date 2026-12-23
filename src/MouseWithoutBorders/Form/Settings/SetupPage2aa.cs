// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Drawing;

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
                "请在服务端电脑上打开 DWB 并选择「作为服务端」，然后把界面上显示的安全密钥与电脑名称填入下方。\r\n\r\n提示：如果电脑名称无法解析，可直接填写服务端显示的局域网 IP 地址。",
                Color.White,
                "连接服务端");
        }
    }
}
