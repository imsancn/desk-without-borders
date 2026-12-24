// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;

using MouseWithoutBorders.Core;

namespace MouseWithoutBorders
{
    public partial class SetupPage5 : SettingsFormPage
    {
        internal override int WizardStepIndex => 3;

        public SetupPage5()
            : this(isServer: false, peerName: null, isIpPairing: false)
        {
        }

        public SetupPage5(bool isServer, string peerName = null, bool isIpPairing = false)
        {
            InitializeComponent();

            string trimmedPeer = peerName?.Trim();
            if (!string.IsNullOrEmpty(trimmedPeer))
            {
                if (isIpPairing)
                {
                    label2.Text = $"本机已成功与「{trimmedPeer}」完成配对并建立加密连接。\r\n点击下方按钮后将打开主控制中心，您可以在其中调整屏幕左右排列顺序。";
                }
                else
                {
                    label2.Text = isServer
                        ? $"本机（服务端）已成功与客户端「{trimmedPeer}」建立加密连接。\r\n点击下方按钮后将打开主控制中心，您可以在其中调整屏幕左右排列顺序。"
                        : $"本机（客户端）已成功连接到服务端「{trimmedPeer}」。\r\n点击下方按钮后将打开主控制中心，您可以在其中调整屏幕左右排列顺序。";
                }
            }
            else
            {
                label2.Text = "点击下方按钮后将打开主控制中心，您可以在其中调整屏幕左右排列顺序，或随时通过右下角系统托盘图标重新打开设置。";
            }
        }

        private void DoneButtonClick(object sender, EventArgs e)
        {
            MachineStuff.CloseSetupForm();
            MachineStuff.ShowMachineMatrix();
        }
    }
}
