// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;

using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;

namespace MouseWithoutBorders
{
    public partial class SetupPage5 : SettingsFormPage
    {
        private readonly bool _isServer;
        private readonly bool _isIpPairing;
        private readonly string _peerName;

        internal override int WizardStepIndex => 3;

        public SetupPage5()
            : this(isServer: false, peerName: null, isIpPairing: false)
        {
        }

        public SetupPage5(bool isServer, string peerName = null, bool isIpPairing = false)
        {
            _isServer = isServer;
            _isIpPairing = isIpPairing;
            _peerName = peerName?.Trim();
            InitializeComponent();
            ApplyLanguage();
        }

        internal override void ApplyLanguage()
        {
            base.ApplyLanguage();
            titleLabel.Text = Loc.T("设置已完成", "Setup Complete");
            tipLabel.Text = Loc.T("提示：可随时从系统托盘图标打开主控制中心或重新运行配对向导", "Tip: Open Settings or re-run the wizard anytime from the system tray icon");
            DoneButton.Text = Loc.T("完成并进入主控制中心", "Finish & Open Settings");

            if (!string.IsNullOrEmpty(_peerName))
            {
                if (_isIpPairing)
                {
                    label2.Text = Loc.F(
                        "本机已成功与「{0}」完成配对并建立加密连接。\r\n点击下方按钮后将打开主控制中心，您可以在其中调整屏幕左右排列顺序。",
                        "Successfully paired with \"{0}\" over an encrypted connection.\r\nClick below to open Settings and arrange your screen layout.",
                        _peerName);
                }
                else
                {
                    label2.Text = _isServer
                        ? Loc.F(
                            "本机（服务端）已成功与客户端「{0}」建立加密连接。\r\n点击下方按钮后将打开主控制中心，您可以在其中调整屏幕左右排列顺序。",
                            "This PC (server) connected securely to client \"{0}\".\r\nClick below to open Settings and arrange your screen layout.",
                            _peerName)
                        : Loc.F(
                            "本机（客户端）已成功连接到服务端「{0}」。\r\n点击下方按钮后将打开主控制中心，您可以在其中调整屏幕左右排列顺序。",
                            "This PC (client) connected securely to server \"{0}\".\r\nClick below to open Settings and arrange your screen layout.",
                            _peerName);
                }
            }
            else
            {
                label2.Text = Loc.T(
                    "点击下方按钮后将打开主控制中心，您可以在其中调整屏幕左右排列顺序，或随时通过右下角系统托盘图标重新打开设置。",
                    "Click below to open Settings and arrange your screen layout, or reopen Settings anytime from the system tray icon.");
            }
        }

        private void DoneButtonClick(object sender, EventArgs e)
        {
            MachineStuff.CloseSetupForm();
            MachineStuff.ShowMachineMatrix();
        }
    }
}
