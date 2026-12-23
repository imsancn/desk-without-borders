// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Drawing;

namespace MouseWithoutBorders
{
    public partial class SetupPage2ab : SetupPage2a
    {
        public SetupPage2ab()
            : this(null)
        {
        }

        public SetupPage2ab(string failureMessage)
            : base(restorePreviousInput: true)
        {
            InitializeComponent();
            var message = !string.IsNullOrWhiteSpace(failureMessage)
                ? failureMessage
                : "无法连接到服务端。请确认两台电脑处于同一局域网、防火墙已放行端口 15100-15101，且下方密钥（区分大小写）与服务端名称/IP 准确无误。";
            ConfigureHeader(
                "连接服务端失败",
                message,
                Color.FromArgb(255, 244, 150),
                "重新连接");
        }
    }
}
