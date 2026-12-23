using System.Windows.Forms;

namespace MouseWithoutBorders
{
    partial class SetupPage1
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.label1 = new System.Windows.Forms.Label();
            this.labelSubtitle = new System.Windows.Forms.Label();
            this.panel1 = new System.Windows.Forms.Panel();
            this.localInfoPanel = new System.Windows.Forms.Panel();
            this.localInfoTitle = new System.Windows.Forms.Label();
            this.localNameLabel = new System.Windows.Forms.Label();
            this.localIpLabel = new System.Windows.Forms.Label();
            this.copyIpButton = new System.Windows.Forms.Button();
            this.listeningStatusLabel = new System.Windows.Forms.Label();
            this.panel2 = new System.Windows.Forms.Panel();
            this.targetIpCaption = new System.Windows.Forms.Label();
            this.TargetIpField = new MouseWithoutBorders.ColorBorderField();
            this.IpHintLabel = new System.Windows.Forms.Label();
            this.StartPairButton = new MouseWithoutBorders.ImageButton();
            this.panel3 = new System.Windows.Forms.Panel();
            this.fallbackLabel = new System.Windows.Forms.Label();
            this.showKeyButton = new System.Windows.Forms.Button();
            this.inputKeyButton = new System.Windows.Forms.Button();
            this.skipToMainButton = new System.Windows.Forms.Button();
            this.localInfoPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.StartPairButton)).BeginInit();
            this.SuspendLayout();
            //
            // label1
            //
            this.label1.Font = new System.Drawing.Font("Microsoft YaHei UI", 18F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label1.ForeColor = System.Drawing.Color.White;
            this.label1.Location = new System.Drawing.Point(68, 10);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(317, 36);
            this.label1.TabIndex = 1;
            this.label1.Text = "快速配对电脑";
            this.label1.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // labelSubtitle
            //
            this.labelSubtitle.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.labelSubtitle.ForeColor = System.Drawing.Color.FromArgb(225, 242, 255);
            this.labelSubtitle.Location = new System.Drawing.Point(68, 45);
            this.labelSubtitle.Name = "labelSubtitle";
            this.labelSubtitle.Size = new System.Drawing.Size(317, 20);
            this.labelSubtitle.TabIndex = 2;
            this.labelSubtitle.Text = "输入对方局域网 IP 即可配对，无需复制密钥";
            this.labelSubtitle.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // panel1
            //
            this.panel1.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.panel1.BackColor = System.Drawing.Color.White;
            this.panel1.Location = new System.Drawing.Point(30, 72);
            this.panel1.Name = "panel1";
            this.panel1.Size = new System.Drawing.Size(393, 1);
            this.panel1.TabIndex = 3;
            //
            // localInfoPanel
            //
            this.localInfoPanel.BackColor = System.Drawing.Color.FromArgb(24, 114, 198);
            this.localInfoPanel.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.localInfoPanel.Controls.Add(this.localInfoTitle);
            this.localInfoPanel.Controls.Add(this.localNameLabel);
            this.localInfoPanel.Controls.Add(this.localIpLabel);
            this.localInfoPanel.Controls.Add(this.copyIpButton);
            this.localInfoPanel.Location = new System.Drawing.Point(30, 82);
            this.localInfoPanel.Name = "localInfoPanel";
            this.localInfoPanel.Size = new System.Drawing.Size(393, 86);
            this.localInfoPanel.TabIndex = 4;
            //
            // localInfoTitle
            //
            this.localInfoTitle.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.localInfoTitle.ForeColor = System.Drawing.Color.FromArgb(195, 234, 255);
            this.localInfoTitle.Location = new System.Drawing.Point(12, 8);
            this.localInfoTitle.Name = "localInfoTitle";
            this.localInfoTitle.Size = new System.Drawing.Size(369, 18);
            this.localInfoTitle.TabIndex = 0;
            this.localInfoTitle.Text = "本机信息（可告知对方用于发起配对）";
            //
            // localNameLabel
            //
            this.localNameLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 9.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.localNameLabel.ForeColor = System.Drawing.Color.White;
            this.localNameLabel.Location = new System.Drawing.Point(12, 29);
            this.localNameLabel.Name = "localNameLabel";
            this.localNameLabel.Size = new System.Drawing.Size(369, 20);
            this.localNameLabel.TabIndex = 1;
            this.localNameLabel.Text = "电脑名称：";
            //
            // localIpLabel
            //
            this.localIpLabel.Font = new System.Drawing.Font("Consolas", 10F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.localIpLabel.ForeColor = System.Drawing.Color.White;
            this.localIpLabel.Location = new System.Drawing.Point(12, 52);
            this.localIpLabel.Name = "localIpLabel";
            this.localIpLabel.Size = new System.Drawing.Size(288, 24);
            this.localIpLabel.TabIndex = 2;
            this.localIpLabel.Text = "局域网 IP：检测中...";
            this.localIpLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // copyIpButton
            //
            this.copyIpButton.BackColor = System.Drawing.Color.FromArgb(0, 90, 158);
            this.copyIpButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.copyIpButton.FlatAppearance.BorderSize = 0;
            this.copyIpButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.copyIpButton.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F);
            this.copyIpButton.ForeColor = System.Drawing.Color.White;
            this.copyIpButton.Location = new System.Drawing.Point(306, 51);
            this.copyIpButton.Name = "copyIpButton";
            this.copyIpButton.Size = new System.Drawing.Size(74, 24);
            this.copyIpButton.TabIndex = 3;
            this.copyIpButton.Text = "复制 IP";
            this.copyIpButton.UseVisualStyleBackColor = false;
            this.copyIpButton.Click += new System.EventHandler(this.CopyIpButtonClick);
            //
            // listeningStatusLabel
            //
            this.listeningStatusLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.listeningStatusLabel.ForeColor = System.Drawing.Color.FromArgb(215, 255, 215);
            this.listeningStatusLabel.Location = new System.Drawing.Point(30, 173);
            this.listeningStatusLabel.Name = "listeningStatusLabel";
            this.listeningStatusLabel.Size = new System.Drawing.Size(393, 18);
            this.listeningStatusLabel.TabIndex = 5;
            this.listeningStatusLabel.Text = "正在启动监听...";
            this.listeningStatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // panel2
            //
            this.panel2.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.panel2.BackColor = System.Drawing.Color.White;
            this.panel2.Location = new System.Drawing.Point(30, 198);
            this.panel2.Name = "panel2";
            this.panel2.Size = new System.Drawing.Size(393, 1);
            this.panel2.TabIndex = 6;
            //
            // targetIpCaption
            //
            this.targetIpCaption.Font = new System.Drawing.Font("Microsoft YaHei UI", 9.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.targetIpCaption.ForeColor = System.Drawing.Color.White;
            this.targetIpCaption.Location = new System.Drawing.Point(30, 208);
            this.targetIpCaption.Name = "targetIpCaption";
            this.targetIpCaption.Size = new System.Drawing.Size(393, 20);
            this.targetIpCaption.TabIndex = 7;
            this.targetIpCaption.Text = "输入对方电脑的局域网 IP 地址主动配对";
            //
            // TargetIpField
            //
            this.TargetIpField.BackColor = System.Drawing.Color.FromArgb(177, 208, 238);
            this.TargetIpField.BorderColor = System.Drawing.Color.FromArgb(177, 208, 238);
            this.TargetIpField.BorderSize = 2;
            this.TargetIpField.FocusColor = System.Drawing.Color.FromArgb(251, 176, 64);
            this.TargetIpField.Font = new System.Drawing.Font("Consolas", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.TargetIpField.Location = new System.Drawing.Point(30, 232);
            this.TargetIpField.Margin = new System.Windows.Forms.Padding(0);
            this.TargetIpField.MaximumLength = 126;
            this.TargetIpField.Name = "TargetIpField";
            this.TargetIpField.PlaceholderText = "例如：192.168.1.100";
            this.TargetIpField.Size = new System.Drawing.Size(393, 30);
            this.TargetIpField.TabIndex = 0;
            this.TargetIpField.FieldTextChanged += new System.EventHandler(this.TargetIpFieldTextChanged);
            this.TargetIpField.FieldKeyDown += new System.Windows.Forms.KeyEventHandler(this.TargetIpFieldKeyDown);
            //
            // IpHintLabel
            //
            this.IpHintLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.IpHintLabel.ForeColor = System.Drawing.Color.FromArgb(225, 242, 255);
            this.IpHintLabel.Location = new System.Drawing.Point(30, 267);
            this.IpHintLabel.Name = "IpHintLabel";
            this.IpHintLabel.Size = new System.Drawing.Size(393, 20);
            this.IpHintLabel.TabIndex = 8;
            this.IpHintLabel.Text = "也可填写对方电脑名称，按回车或点击按钮发起配对";
            //
            // StartPairButton
            //
            this.StartPairButton.BackColor = System.Drawing.Color.Transparent;
            this.StartPairButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.StartPairButton.DisabledImage = null;
            this.StartPairButton.DownImage = null;
            this.StartPairButton.Enabled = false;
            this.StartPairButton.HoverImage = null;
            this.StartPairButton.Location = new System.Drawing.Point(30, 294);
            this.StartPairButton.Name = "StartPairButton";
            this.StartPairButton.NormalImage = null;
            this.StartPairButton.OverlayBackColor = System.Drawing.Color.FromArgb(16, 137, 62);
            this.StartPairButton.OverlayText = "发起配对请求";
            this.StartPairButton.Size = new System.Drawing.Size(393, 44);
            this.StartPairButton.TabIndex = 9;
            this.StartPairButton.TabStop = false;
            this.StartPairButton.Click += new System.EventHandler(this.StartPairButtonClick);
            //
            // panel3
            //
            this.panel3.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.panel3.BackColor = System.Drawing.Color.White;
            this.panel3.Location = new System.Drawing.Point(30, 352);
            this.panel3.Name = "panel3";
            this.panel3.Size = new System.Drawing.Size(393, 1);
            this.panel3.TabIndex = 10;
            //
            // fallbackLabel
            //
            this.fallbackLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.fallbackLabel.ForeColor = System.Drawing.Color.FromArgb(220, 240, 255);
            this.fallbackLabel.Location = new System.Drawing.Point(30, 360);
            this.fallbackLabel.Name = "fallbackLabel";
            this.fallbackLabel.Size = new System.Drawing.Size(393, 18);
            this.fallbackLabel.TabIndex = 11;
            this.fallbackLabel.Text = "其他方式（手动密钥 / 兼容其他版本）：";
            //
            // showKeyButton
            //
            this.showKeyButton.BackColor = System.Drawing.Color.FromArgb(0, 90, 158);
            this.showKeyButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.showKeyButton.FlatAppearance.BorderSize = 0;
            this.showKeyButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.showKeyButton.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F);
            this.showKeyButton.ForeColor = System.Drawing.Color.White;
            this.showKeyButton.Location = new System.Drawing.Point(30, 382);
            this.showKeyButton.Name = "showKeyButton";
            this.showKeyButton.Size = new System.Drawing.Size(124, 34);
            this.showKeyButton.TabIndex = 12;
            this.showKeyButton.Text = "显示本机密钥";
            this.showKeyButton.UseVisualStyleBackColor = false;
            this.showKeyButton.Click += new System.EventHandler(this.ShowKeyButtonClick);
            //
            // inputKeyButton
            //
            this.inputKeyButton.BackColor = System.Drawing.Color.FromArgb(0, 90, 158);
            this.inputKeyButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.inputKeyButton.FlatAppearance.BorderSize = 0;
            this.inputKeyButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.inputKeyButton.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F);
            this.inputKeyButton.ForeColor = System.Drawing.Color.White;
            this.inputKeyButton.Location = new System.Drawing.Point(164, 382);
            this.inputKeyButton.Name = "inputKeyButton";
            this.inputKeyButton.Size = new System.Drawing.Size(124, 34);
            this.inputKeyButton.TabIndex = 13;
            this.inputKeyButton.Text = "输入密钥连接";
            this.inputKeyButton.UseVisualStyleBackColor = false;
            this.inputKeyButton.Click += new System.EventHandler(this.InputKeyButtonClick);
            //
            // skipToMainButton
            //
            this.skipToMainButton.BackColor = System.Drawing.Color.FromArgb(0, 90, 158);
            this.skipToMainButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.skipToMainButton.FlatAppearance.BorderSize = 0;
            this.skipToMainButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.skipToMainButton.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F);
            this.skipToMainButton.ForeColor = System.Drawing.Color.White;
            this.skipToMainButton.Location = new System.Drawing.Point(299, 382);
            this.skipToMainButton.Name = "skipToMainButton";
            this.skipToMainButton.Size = new System.Drawing.Size(124, 34);
            this.skipToMainButton.TabIndex = 14;
            this.skipToMainButton.Text = "稍后进入主界面";
            this.skipToMainButton.UseVisualStyleBackColor = false;
            this.skipToMainButton.Click += new System.EventHandler(this.SkipToMainButtonClick);
            //
            // SetupPage1
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.DodgerBlue;
            this.Controls.Add(this.skipToMainButton);
            this.Controls.Add(this.inputKeyButton);
            this.Controls.Add(this.showKeyButton);
            this.Controls.Add(this.fallbackLabel);
            this.Controls.Add(this.panel3);
            this.Controls.Add(this.StartPairButton);
            this.Controls.Add(this.IpHintLabel);
            this.Controls.Add(this.TargetIpField);
            this.Controls.Add(this.targetIpCaption);
            this.Controls.Add(this.panel2);
            this.Controls.Add(this.listeningStatusLabel);
            this.Controls.Add(this.localInfoPanel);
            this.Controls.Add(this.panel1);
            this.Controls.Add(this.labelSubtitle);
            this.Controls.Add(this.label1);
            this.DoubleBuffered = true;
            this.Name = "SetupPage1";
            this.Size = new System.Drawing.Size(453, 438);
            this.Controls.SetChildIndex(this.label1, 0);
            this.Controls.SetChildIndex(this.labelSubtitle, 0);
            this.Controls.SetChildIndex(this.panel1, 0);
            this.Controls.SetChildIndex(this.localInfoPanel, 0);
            this.Controls.SetChildIndex(this.listeningStatusLabel, 0);
            this.Controls.SetChildIndex(this.panel2, 0);
            this.Controls.SetChildIndex(this.targetIpCaption, 0);
            this.Controls.SetChildIndex(this.TargetIpField, 0);
            this.Controls.SetChildIndex(this.IpHintLabel, 0);
            this.Controls.SetChildIndex(this.StartPairButton, 0);
            this.Controls.SetChildIndex(this.panel3, 0);
            this.Controls.SetChildIndex(this.fallbackLabel, 0);
            this.Controls.SetChildIndex(this.showKeyButton, 0);
            this.Controls.SetChildIndex(this.inputKeyButton, 0);
            this.Controls.SetChildIndex(this.skipToMainButton, 0);
            this.localInfoPanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.StartPairButton)).EndInit();
            this.ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Label labelSubtitle;
        private System.Windows.Forms.Panel panel1;
        private System.Windows.Forms.Panel localInfoPanel;
        private System.Windows.Forms.Label localInfoTitle;
        private System.Windows.Forms.Label localNameLabel;
        private System.Windows.Forms.Label localIpLabel;
        private System.Windows.Forms.Button copyIpButton;
        private System.Windows.Forms.Label listeningStatusLabel;
        private System.Windows.Forms.Panel panel2;
        private System.Windows.Forms.Label targetIpCaption;
        private ColorBorderField TargetIpField;
        private System.Windows.Forms.Label IpHintLabel;
        private ImageButton StartPairButton;
        private System.Windows.Forms.Panel panel3;
        private System.Windows.Forms.Label fallbackLabel;
        private System.Windows.Forms.Button showKeyButton;
        private System.Windows.Forms.Button inputKeyButton;
        private System.Windows.Forms.Button skipToMainButton;
    }
}
