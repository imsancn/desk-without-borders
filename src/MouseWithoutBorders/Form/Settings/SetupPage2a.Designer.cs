namespace MouseWithoutBorders
{
    using System.Windows.Forms;

    partial class SetupPage2a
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
            this.headerTitleLabel = new System.Windows.Forms.Label();
            this.headerPanel = new System.Windows.Forms.Panel();
            this.headerDescriptionLabel = new System.Windows.Forms.Label();
            this.panelDivider = new System.Windows.Forms.Panel();
            this.label6 = new System.Windows.Forms.Label();
            this.label2 = new System.Windows.Forms.Label();
            this.ExpandHelpButton = new MouseWithoutBorders.ImageButton();
            this.CollapseHelpButton = new MouseWithoutBorders.ImageButton();
            this.PasteKeyButton = new System.Windows.Forms.Button();
            this.SecurityCodeField = new MouseWithoutBorders.ColorBorderField();
            this.KeyHintLabel = new System.Windows.Forms.Label();
            this.label3 = new System.Windows.Forms.Label();
            this.ComputerNameField = new MouseWithoutBorders.ColorBorderField();
            this.HostHintLabel = new System.Windows.Forms.Label();
            this.LinkButton = new MouseWithoutBorders.ImageButton();
            this.HelpLabel = new System.Windows.Forms.Label();
            ((System.ComponentModel.ISupportInitialize)(this.LinkButton)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.ExpandHelpButton)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.CollapseHelpButton)).BeginInit();
            this.SuspendLayout();
            //
            // headerTitleLabel
            //
            this.headerTitleLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.headerTitleLabel.ForeColor = System.Drawing.Color.White;
            this.headerTitleLabel.Location = new System.Drawing.Point(68, 18);
            this.headerTitleLabel.Name = "label1";
            this.headerTitleLabel.Size = new System.Drawing.Size(317, 42);
            this.headerTitleLabel.TabIndex = 32;
            this.headerTitleLabel.Text = "客户端连接服务端";
            this.headerTitleLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // headerPanel
            //
            this.headerPanel.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.headerPanel.BackColor = System.Drawing.Color.White;
            this.headerPanel.Location = new System.Drawing.Point(36, 66);
            this.headerPanel.Name = "panel1";
            this.headerPanel.Size = new System.Drawing.Size(381, 1);
            this.headerPanel.TabIndex = 33;
            //
            // headerDescriptionLabel
            //
            this.headerDescriptionLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 9.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.headerDescriptionLabel.ForeColor = System.Drawing.Color.White;
            this.headerDescriptionLabel.Location = new System.Drawing.Point(36, 76);
            this.headerDescriptionLabel.Name = "label4";
            this.headerDescriptionLabel.Size = new System.Drawing.Size(381, 74);
            this.headerDescriptionLabel.TabIndex = 34;
            this.headerDescriptionLabel.Text = string.Empty;
            this.headerDescriptionLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // panelDivider
            //
            this.panelDivider.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.panelDivider.BackColor = System.Drawing.Color.White;
            this.panelDivider.Location = new System.Drawing.Point(36, 158);
            this.panelDivider.Name = "panelDivider";
            this.panelDivider.Size = new System.Drawing.Size(381, 1);
            this.panelDivider.TabIndex = 30;
            //
            // label6
            //
            this.label6.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label6.ForeColor = System.Drawing.Color.FromArgb(200, 238, 255);
            this.label6.Location = new System.Drawing.Point(36, 170);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(160, 18);
            this.label6.TabIndex = 7;
            this.label6.Text = "安全密钥（区分大小写）";
            this.label6.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
            //
            // label2
            //
            this.label2.AutoSize = true;
            this.label2.BackColor = System.Drawing.Color.Transparent;
            this.label2.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label2.ForeColor = System.Drawing.Color.White;
            this.label2.Location = new System.Drawing.Point(214, 171);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(80, 16);
            this.label2.TabIndex = 23;
            this.label2.Text = "在哪里查看？";
            //
            // ExpandHelpButton
            //
            this.ExpandHelpButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.ExpandHelpButton.DisabledImage = null;
            this.ExpandHelpButton.DownImage = global::MouseWithoutBorders.Properties.Images.expand_button_click;
            this.ExpandHelpButton.HoverImage = global::MouseWithoutBorders.Properties.Images.expand_button_highlight;
            this.ExpandHelpButton.Image = global::MouseWithoutBorders.Properties.Images.expand_button_normal;
            this.ExpandHelpButton.Location = new System.Drawing.Point(306, 173);
            this.ExpandHelpButton.Name = "ExpandHelpButton";
            this.ExpandHelpButton.NormalImage = global::MouseWithoutBorders.Properties.Images.expand_button_normal;
            this.ExpandHelpButton.Size = new System.Drawing.Size(12, 12);
            this.ExpandHelpButton.TabIndex = 24;
            this.ExpandHelpButton.TabStop = false;
            this.ExpandHelpButton.Click += new System.EventHandler(this.ExpandHelpButtonClick);
            //
            // CollapseHelpButton
            //
            this.CollapseHelpButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.CollapseHelpButton.DisabledImage = null;
            this.CollapseHelpButton.DownImage = global::MouseWithoutBorders.Properties.Images.collapse_button_click;
            this.CollapseHelpButton.HoverImage = global::MouseWithoutBorders.Properties.Images.collapse_button_hover;
            this.CollapseHelpButton.Image = global::MouseWithoutBorders.Properties.Images.collapse_button_normal;
            this.CollapseHelpButton.Location = new System.Drawing.Point(306, 173);
            this.CollapseHelpButton.Name = "CollapseHelpButton";
            this.CollapseHelpButton.NormalImage = global::MouseWithoutBorders.Properties.Images.collapse_button_normal;
            this.CollapseHelpButton.Size = new System.Drawing.Size(12, 12);
            this.CollapseHelpButton.TabIndex = 25;
            this.CollapseHelpButton.TabStop = false;
            this.CollapseHelpButton.Visible = false;
            this.CollapseHelpButton.Click += new System.EventHandler(this.CollapseHelpButtonClick);
            //
            // PasteKeyButton
            //
            this.PasteKeyButton.BackColor = System.Drawing.Color.FromArgb(0, 103, 192);
            this.PasteKeyButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.PasteKeyButton.FlatAppearance.BorderSize = 0;
            this.PasteKeyButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.PasteKeyButton.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F);
            this.PasteKeyButton.ForeColor = System.Drawing.Color.White;
            this.PasteKeyButton.Location = new System.Drawing.Point(344, 166);
            this.PasteKeyButton.Name = "PasteKeyButton";
            this.PasteKeyButton.Size = new System.Drawing.Size(73, 22);
            this.PasteKeyButton.TabIndex = 28;
            this.PasteKeyButton.Text = "粘贴密钥";
            this.PasteKeyButton.UseVisualStyleBackColor = false;
            this.PasteKeyButton.Click += new System.EventHandler(this.PasteKeyButtonClick);
            //
            // SecurityCodeField
            //
            this.SecurityCodeField.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(177)))), ((int)(((byte)(208)))), ((int)(((byte)(238)))));
            this.SecurityCodeField.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(177)))), ((int)(((byte)(208)))), ((int)(((byte)(238)))));
            this.SecurityCodeField.BorderSize = 2;
            this.SecurityCodeField.FocusColor = System.Drawing.Color.FromArgb(((int)(((byte)(251)))), ((int)(((byte)(176)))), ((int)(((byte)(64)))));
            this.SecurityCodeField.Font = new System.Drawing.Font("Consolas", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.SecurityCodeField.Location = new System.Drawing.Point(36, 192);
            this.SecurityCodeField.Margin = new System.Windows.Forms.Padding(0);
            this.SecurityCodeField.MaximumLength = 64;
            this.SecurityCodeField.Name = "SecurityCodeField";
            this.SecurityCodeField.Size = new System.Drawing.Size(381, 28);
            this.SecurityCodeField.TabIndex = 0;
            this.SecurityCodeField.FieldTextChanged += new System.EventHandler(this.SecurityCodeFieldFieldTextChanged);
            //
            // KeyHintLabel
            //
            this.KeyHintLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.KeyHintLabel.ForeColor = System.Drawing.Color.FromArgb(225, 242, 255);
            this.KeyHintLabel.Location = new System.Drawing.Point(36, 224);
            this.KeyHintLabel.Name = "KeyHintLabel";
            this.KeyHintLabel.Size = new System.Drawing.Size(381, 20);
            this.KeyHintLabel.TabIndex = 29;
            this.KeyHintLabel.Text = "请输入服务端显示的 16 位以上安全密钥（输入时可忽略空格）";
            //
            // label3
            //
            this.label3.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label3.ForeColor = System.Drawing.Color.FromArgb(200, 238, 255);
            this.label3.Location = new System.Drawing.Point(36, 250);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(381, 18);
            this.label3.TabIndex = 13;
            this.label3.Text = "服务端电脑名称（或局域网 IP 地址）";
            this.label3.TextAlign = System.Drawing.ContentAlignment.BottomLeft;
            //
            // ComputerNameField
            //
            this.ComputerNameField.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(177)))), ((int)(((byte)(208)))), ((int)(((byte)(238)))));
            this.ComputerNameField.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(177)))), ((int)(((byte)(208)))), ((int)(((byte)(238)))));
            this.ComputerNameField.BorderSize = 2;
            this.ComputerNameField.FocusColor = System.Drawing.Color.FromArgb(((int)(((byte)(251)))), ((int)(((byte)(176)))), ((int)(((byte)(64)))));
            this.ComputerNameField.Font = new System.Drawing.Font("Microsoft YaHei UI", 12F);
            this.ComputerNameField.Location = new System.Drawing.Point(36, 272);
            this.ComputerNameField.Margin = new System.Windows.Forms.Padding(0);
            this.ComputerNameField.MaximumLength = 126;
            this.ComputerNameField.Name = "ComputerNameField";
            this.ComputerNameField.Size = new System.Drawing.Size(381, 28);
            this.ComputerNameField.TabIndex = 1;
            this.ComputerNameField.FieldTextChanged += new System.EventHandler(this.ComputerNameFieldFieldTextChanged);
            //
            // HostHintLabel
            //
            this.HostHintLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.HostHintLabel.ForeColor = System.Drawing.Color.FromArgb(225, 242, 255);
            this.HostHintLabel.Location = new System.Drawing.Point(36, 306);
            this.HostHintLabel.Name = "HostHintLabel";
            this.HostHintLabel.Size = new System.Drawing.Size(381, 22);
            this.HostHintLabel.TabIndex = 31;
            this.HostHintLabel.Text = "示例：DESKTOP-XXXX 或 192.168.1.100（不可填本机名称）";
            //
            // LinkButton
            //
            this.LinkButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.LinkButton.DisabledImage = global::MouseWithoutBorders.Properties.Images.link_button_disabled;
            this.LinkButton.DownImage = global::MouseWithoutBorders.Properties.Images.link_button_click;
            this.LinkButton.Enabled = false;
            this.LinkButton.HoverImage = global::MouseWithoutBorders.Properties.Images.link_button_hover;
            this.LinkButton.Image = global::MouseWithoutBorders.Properties.Images.link_button_normal;
            this.LinkButton.Location = new System.Drawing.Point(156, 356);
            this.LinkButton.Name = "LinkButton";
            this.LinkButton.NormalImage = global::MouseWithoutBorders.Properties.Images.link_button_normal;
            this.LinkButton.OverlayBackColor = System.Drawing.Color.FromArgb(16, 137, 62);
            this.LinkButton.OverlayText = "连接服务端";
            this.LinkButton.Size = new System.Drawing.Size(140, 44);
            this.LinkButton.TabIndex = 15;
            this.LinkButton.TabStop = false;
            this.LinkButton.Click += new System.EventHandler(this.LinkButtonClick);
            //
            // HelpLabel
            //
            this.HelpLabel.BackColor = System.Drawing.Color.FromArgb(30, 118, 196);
            this.HelpLabel.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.HelpLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 9.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.HelpLabel.ForeColor = System.Drawing.Color.White;
            this.HelpLabel.Location = new System.Drawing.Point(36, 192);
            this.HelpLabel.Name = "HelpLabel";
            this.HelpLabel.Padding = new System.Windows.Forms.Padding(8);
            this.HelpLabel.Size = new System.Drawing.Size(381, 130);
            this.HelpLabel.TabIndex = 26;
            this.HelpLabel.Text = "请在服务端（第一台主机）电脑上打开 DWB 向导并选择「作为服务端」，界面会直接显示：\r\n\r\n1. 安全密钥（严格区分大小写，可点“复制密钥”）\r\n2. 服务端电脑名称与局域网 IP 地址\r\n\r\n若服务端已完成配对，也可右键托盘图标打开“设置”查看。";
            this.HelpLabel.Visible = false;
            //
            // SetupPage2a
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.DodgerBlue;
            this.Controls.Add(this.headerDescriptionLabel);
            this.Controls.Add(this.headerPanel);
            this.Controls.Add(this.headerTitleLabel);
            this.Controls.Add(this.HelpLabel);
            this.Controls.Add(this.LinkButton);
            this.Controls.Add(this.HostHintLabel);
            this.Controls.Add(this.ComputerNameField);
            this.Controls.Add(this.label3);
            this.Controls.Add(this.KeyHintLabel);
            this.Controls.Add(this.SecurityCodeField);
            this.Controls.Add(this.PasteKeyButton);
            this.Controls.Add(this.CollapseHelpButton);
            this.Controls.Add(this.ExpandHelpButton);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.label6);
            this.Controls.Add(this.panelDivider);
            this.DoubleBuffered = true;
            this.Name = "SetupPage2a";
            this.Size = new System.Drawing.Size(453, 438);
            this.Controls.SetChildIndex(this.headerTitleLabel, 0);
            this.Controls.SetChildIndex(this.headerPanel, 0);
            this.Controls.SetChildIndex(this.headerDescriptionLabel, 0);
            this.Controls.SetChildIndex(this.panelDivider, 0);
            this.Controls.SetChildIndex(this.label6, 0);
            this.Controls.SetChildIndex(this.label2, 0);
            this.Controls.SetChildIndex(this.ExpandHelpButton, 0);
            this.Controls.SetChildIndex(this.CollapseHelpButton, 0);
            this.Controls.SetChildIndex(this.PasteKeyButton, 0);
            this.Controls.SetChildIndex(this.SecurityCodeField, 0);
            this.Controls.SetChildIndex(this.KeyHintLabel, 0);
            this.Controls.SetChildIndex(this.label3, 0);
            this.Controls.SetChildIndex(this.ComputerNameField, 0);
            this.Controls.SetChildIndex(this.HostHintLabel, 0);
            this.Controls.SetChildIndex(this.LinkButton, 0);
            this.Controls.SetChildIndex(this.HelpLabel, 0);
            ((System.ComponentModel.ISupportInitialize)(this.LinkButton)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.ExpandHelpButton)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.CollapseHelpButton)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Label headerTitleLabel;
        private System.Windows.Forms.Panel headerPanel;
        private System.Windows.Forms.Label headerDescriptionLabel;
        private System.Windows.Forms.Panel panelDivider;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.Label label2;
        private ImageButton ExpandHelpButton;
        private ImageButton CollapseHelpButton;
        private System.Windows.Forms.Button PasteKeyButton;
        protected ColorBorderField SecurityCodeField;
        private System.Windows.Forms.Label KeyHintLabel;
        private System.Windows.Forms.Label label3;
        protected ColorBorderField ComputerNameField;
        private System.Windows.Forms.Label HostHintLabel;
        protected ImageButton LinkButton;
        private System.Windows.Forms.Label HelpLabel;
    }
}
