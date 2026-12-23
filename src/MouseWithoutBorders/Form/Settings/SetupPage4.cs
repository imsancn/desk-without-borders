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
        private readonly bool _isIpPairing;
        private readonly string _peerName;

        public SetupPage4()
            : this(isServer: false, peerName: null, isIpPairing: false)
        {
        }

        public SetupPage4(bool isServer, string peerName = null, bool isIpPairing = false)
        {
            _isServer = isServer;
            _isIpPairing = isIpPairing;
            _peerName = peerName?.Trim();
            Setting.Values.FirstRun = false;
            InitializeComponent();

            if (_isIpPairing)
            {
                label1.Text = "配对成功！";
                label5.Text = !string.IsNullOrEmpty(_peerName)
                    ? $"已与电脑 {_peerName} 配对"
                    : "马上就能完成设置...";
            }
            else
            {
                label1.Text = _isServer ? "服务端配对成功！" : "客户端配对成功！";
                label5.Text = !string.IsNullOrEmpty(_peerName)
                    ? (_isServer ? $"已与客户端 {_peerName} 配对" : $"已连接到服务端 {_peerName}")
                    : "马上就能完成设置...";
            }
        }

        private void NextButtonClick(object sender, EventArgs e)
        {
            SendNextPage(new SetupPage5(_isServer, _peerName, _isIpPairing));
        }
    }
}
