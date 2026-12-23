// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;

using MouseWithoutBorders.Class;

namespace MouseWithoutBorders
{
    public partial class SetupPage4 : SettingsFormPage
    {
        private readonly bool _isServer;
        private readonly string _peerName;

        public SetupPage4()
            : this(isServer: false, peerName: null)
        {
        }

        public SetupPage4(bool isServer, string peerName = null)
        {
            _isServer = isServer;
            _peerName = peerName?.Trim();
            Setting.Values.FirstRun = false;
            InitializeComponent();

            label1.Text = _isServer ? "服务端配对成功！" : "客户端配对成功！";
            if (!string.IsNullOrEmpty(_peerName))
            {
                label5.Text = _isServer ? $"已与客户端 {_peerName} 配对" : $"已连接到服务端 {_peerName}";
            }
            else
            {
                label5.Text = "马上就能完成设置...";
            }
        }

        private void NextButtonClick(object sender, EventArgs e)
        {
            SendNextPage(new SetupPage5(_isServer, _peerName));
        }
    }
}
