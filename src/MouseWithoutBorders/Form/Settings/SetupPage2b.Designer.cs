using System.Windows.Forms;

namespace MouseWithoutBorders
{
    partial class SetupPage2b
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
            this.panel2 = new System.Windows.Forms.Panel();
            this.label2 = new System.Windows.Forms.Label();
            this.label6 = new System.Windows.Forms.Label();
            this.SecurityCodeTextBox = new System.Windows.Forms.TextBox();
            this.CopyKeyButton = new System.Windows.Forms.Button();
            this.RegenerateKeyButton = new System.Windows.Forms.Button();
            this.label4 = new System.Windows.Forms.Label();
            this.MachineNameTextBox = new System.Windows.Forms.TextBox();
            this.CopyNameButton = new System.Windows.Forms.Button();
            this.LocalIpCaptionLabel = new System.Windows.Forms.Label();
            this.LocalIpTextBox = new System.Windows.Forms.TextBox();
            this.CopyIpButton = new System.Windows.Forms.Button();
            this.panel1 = new System.Windows.Forms.Panel();
            this.StatusLabel = new System.Windows.Forms.Label();
            this.EnterSettingsButton = new MouseWithoutBorders.ImageButton();
            ((System.ComponentModel.ISupportInitialize)(this.EnterSettingsButton)).BeginInit();
            this.SuspendLayout();
            //
            // label1
            //
            this.label1.Font = new System.Drawing.Font("Microsoft YaHei UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label1.ForeColor = System.Drawing.Color.White;
            this.label1.Location = new System.Drawing.Point(68, 18);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(317, 42);
            this.label1.TabIndex = 2;
            this.label1.Text = "服务端等待连接";
            this.label1.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // panel2
            //
            this.panel2.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.panel2.BackColor = System.Drawing.Color.White;
            this.panel2.Location = new System.Drawing.Point(36, 66);
            this.panel2.Name = "panel2";
            this.panel2.Size = new System.Drawing.Size(381, 1);
            this.panel2.TabIndex = 2;
            //
            // label2
            //
            this.label2.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label2.ForeColor = System.Drawing.Color.White;
            this.label2.Location = new System.Drawing.Point(36, 74);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(381, 44);
            this.label2.TabIndex = 3;
            this.label2.Text = "本机作为服务端已准备就绪。请在另一台电脑打开 DWB 并选择「作为客户端」，填入以下信息完成配对：";
            //
            // label6
            //
            this.label6.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label6.ForeColor = System.Drawing.Color.FromArgb(200, 238, 255);
            this.label6.Location = new System.Drawing.Point(36, 124);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(260, 18);
            this.label6.TabIndex = 4;
            this.label6.Text = "安全密钥（区分大小写）";
            //
            // SecurityCodeTextBox
            //
            this.SecurityCodeTextBox.BackColor = System.Drawing.Color.White;
            this.SecurityCodeTextBox.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.SecurityCodeTextBox.Font = new System.Drawing.Font("Consolas", 11.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.SecurityCodeTextBox.ForeColor = System.Drawing.Color.FromArgb(24, 48, 84);
            this.SecurityCodeTextBox.Location = new System.Drawing.Point(36, 144);
            this.SecurityCodeTextBox.Name = "SecurityCodeTextBox";
            this.SecurityCodeTextBox.ReadOnly = true;
            this.SecurityCodeTextBox.Size = new System.Drawing.Size(232, 26);
            this.SecurityCodeTextBox.TabIndex = 5;
            this.SecurityCodeTextBox.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            //
            // CopyKeyButton
            //
            this.CopyKeyButton.BackColor = System.Drawing.Color.FromArgb(0, 103, 192);
            this.CopyKeyButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.CopyKeyButton.FlatAppearance.BorderSize = 0;
            this.CopyKeyButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.CopyKeyButton.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F);
            this.CopyKeyButton.ForeColor = System.Drawing.Color.White;
            this.CopyKeyButton.Location = new System.Drawing.Point(274, 144);
            this.CopyKeyButton.Name = "CopyKeyButton";
            this.CopyKeyButton.Size = new System.Drawing.Size(64, 26);
            this.CopyKeyButton.TabIndex = 6;
            this.CopyKeyButton.Text = "复制密钥";
            this.CopyKeyButton.UseVisualStyleBackColor = false;
            this.CopyKeyButton.Click += new System.EventHandler(this.CopyKeyButtonClick);
            //
            // RegenerateKeyButton
            //
            this.RegenerateKeyButton.BackColor = System.Drawing.Color.FromArgb(0, 90, 158);
            this.RegenerateKeyButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.RegenerateKeyButton.FlatAppearance.BorderSize = 0;
            this.RegenerateKeyButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.RegenerateKeyButton.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F);
            this.RegenerateKeyButton.ForeColor = System.Drawing.Color.White;
            this.RegenerateKeyButton.Location = new System.Drawing.Point(344, 144);
            this.RegenerateKeyButton.Name = "RegenerateKeyButton";
            this.RegenerateKeyButton.Size = new System.Drawing.Size(73, 26);
            this.RegenerateKeyButton.TabIndex = 7;
            this.RegenerateKeyButton.Text = "重新生成";
            this.RegenerateKeyButton.UseVisualStyleBackColor = false;
            this.RegenerateKeyButton.Click += new System.EventHandler(this.RegenerateKeyButtonClick);
            //
            // label4
            //
            this.label4.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label4.ForeColor = System.Drawing.Color.FromArgb(200, 238, 255);
            this.label4.Location = new System.Drawing.Point(36, 184);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(260, 18);
            this.label4.TabIndex = 8;
            this.label4.Text = "服务端电脑名称";
            //
            // MachineNameTextBox
            //
            this.MachineNameTextBox.BackColor = System.Drawing.Color.White;
            this.MachineNameTextBox.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.MachineNameTextBox.Font = new System.Drawing.Font("Microsoft YaHei UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.MachineNameTextBox.ForeColor = System.Drawing.Color.FromArgb(24, 48, 84);
            this.MachineNameTextBox.Location = new System.Drawing.Point(36, 204);
            this.MachineNameTextBox.Name = "MachineNameTextBox";
            this.MachineNameTextBox.ReadOnly = true;
            this.MachineNameTextBox.Size = new System.Drawing.Size(302, 26);
            this.MachineNameTextBox.TabIndex = 9;
            this.MachineNameTextBox.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            //
            // CopyNameButton
            //
            this.CopyNameButton.BackColor = System.Drawing.Color.FromArgb(0, 103, 192);
            this.CopyNameButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.CopyNameButton.FlatAppearance.BorderSize = 0;
            this.CopyNameButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.CopyNameButton.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F);
            this.CopyNameButton.ForeColor = System.Drawing.Color.White;
            this.CopyNameButton.Location = new System.Drawing.Point(344, 204);
            this.CopyNameButton.Name = "CopyNameButton";
            this.CopyNameButton.Size = new System.Drawing.Size(73, 26);
            this.CopyNameButton.TabIndex = 10;
            this.CopyNameButton.Text = "复制名称";
            this.CopyNameButton.UseVisualStyleBackColor = false;
            this.CopyNameButton.Click += new System.EventHandler(this.CopyNameButtonClick);
            //
            // LocalIpCaptionLabel
            //
            this.LocalIpCaptionLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.LocalIpCaptionLabel.ForeColor = System.Drawing.Color.FromArgb(200, 238, 255);
            this.LocalIpCaptionLabel.Location = new System.Drawing.Point(36, 244);
            this.LocalIpCaptionLabel.Name = "LocalIpCaptionLabel";
            this.LocalIpCaptionLabel.Size = new System.Drawing.Size(340, 18);
            this.LocalIpCaptionLabel.TabIndex = 11;
            this.LocalIpCaptionLabel.Text = "局域网 IP 地址（若电脑名无法解析可填 IP）";
            //
            // LocalIpTextBox
            //
            this.LocalIpTextBox.BackColor = System.Drawing.Color.White;
            this.LocalIpTextBox.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.LocalIpTextBox.Font = new System.Drawing.Font("Consolas", 10.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.LocalIpTextBox.ForeColor = System.Drawing.Color.FromArgb(24, 48, 84);
            this.LocalIpTextBox.Location = new System.Drawing.Point(36, 264);
            this.LocalIpTextBox.Name = "LocalIpTextBox";
            this.LocalIpTextBox.ReadOnly = true;
            this.LocalIpTextBox.Size = new System.Drawing.Size(302, 24);
            this.LocalIpTextBox.TabIndex = 12;
            this.LocalIpTextBox.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            //
            // CopyIpButton
            //
            this.CopyIpButton.BackColor = System.Drawing.Color.FromArgb(0, 103, 192);
            this.CopyIpButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.CopyIpButton.FlatAppearance.BorderSize = 0;
            this.CopyIpButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.CopyIpButton.Font = new System.Drawing.Font("Microsoft YaHei UI", 8.5F);
            this.CopyIpButton.ForeColor = System.Drawing.Color.White;
            this.CopyIpButton.Location = new System.Drawing.Point(344, 264);
            this.CopyIpButton.Name = "CopyIpButton";
            this.CopyIpButton.Size = new System.Drawing.Size(73, 24);
            this.CopyIpButton.TabIndex = 13;
            this.CopyIpButton.Text = "复制 IP";
            this.CopyIpButton.UseVisualStyleBackColor = false;
            this.CopyIpButton.Click += new System.EventHandler(this.CopyIpButtonClick);
            //
            // panel1
            //
            this.panel1.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.panel1.BackColor = System.Drawing.Color.White;
            this.panel1.Location = new System.Drawing.Point(36, 304);
            this.panel1.Name = "panel1";
            this.panel1.Size = new System.Drawing.Size(381, 1);
            this.panel1.TabIndex = 14;
            //
            // StatusLabel
            //
            this.StatusLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.StatusLabel.ForeColor = System.Drawing.Color.White;
            this.StatusLabel.Location = new System.Drawing.Point(36, 312);
            this.StatusLabel.Name = "StatusLabel";
            this.StatusLabel.Size = new System.Drawing.Size(381, 48);
            this.StatusLabel.TabIndex = 15;
            this.StatusLabel.Text = "正在监听端口 15100 / 15101，等待客户端连接...";
            this.StatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // EnterSettingsButton
            //
            this.EnterSettingsButton.Cursor = System.Windows.Forms.Cursors.Hand;
            this.EnterSettingsButton.DisabledImage = null;
            this.EnterSettingsButton.DownImage = null;
            this.EnterSettingsButton.HoverImage = null;
            this.EnterSettingsButton.Location = new System.Drawing.Point(126, 372);
            this.EnterSettingsButton.Name = "EnterSettingsButton";
            this.EnterSettingsButton.NormalImage = null;
            this.EnterSettingsButton.OverlayBackColor = System.Drawing.Color.FromArgb(0, 90, 158);
            this.EnterSettingsButton.OverlayText = "稍后配对，进入主界面";
            this.EnterSettingsButton.Size = new System.Drawing.Size(200, 38);
            this.EnterSettingsButton.TabIndex = 16;
            this.EnterSettingsButton.TabStop = false;
            this.EnterSettingsButton.Click += new System.EventHandler(this.EnterSettingsButtonClick);
            //
            // SetupPage2b
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.DodgerBlue;
            this.Controls.Add(this.EnterSettingsButton);
            this.Controls.Add(this.StatusLabel);
            this.Controls.Add(this.panel1);
            this.Controls.Add(this.CopyIpButton);
            this.Controls.Add(this.LocalIpTextBox);
            this.Controls.Add(this.LocalIpCaptionLabel);
            this.Controls.Add(this.CopyNameButton);
            this.Controls.Add(this.MachineNameTextBox);
            this.Controls.Add(this.label4);
            this.Controls.Add(this.RegenerateKeyButton);
            this.Controls.Add(this.CopyKeyButton);
            this.Controls.Add(this.SecurityCodeTextBox);
            this.Controls.Add(this.label6);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.panel2);
            this.Controls.Add(this.label1);
            this.DoubleBuffered = true;
            this.Name = "SetupPage2b";
            this.Size = new System.Drawing.Size(453, 438);
            this.Controls.SetChildIndex(this.label1, 0);
            this.Controls.SetChildIndex(this.panel2, 0);
            this.Controls.SetChildIndex(this.label2, 0);
            this.Controls.SetChildIndex(this.label6, 0);
            this.Controls.SetChildIndex(this.SecurityCodeTextBox, 0);
            this.Controls.SetChildIndex(this.CopyKeyButton, 0);
            this.Controls.SetChildIndex(this.RegenerateKeyButton, 0);
            this.Controls.SetChildIndex(this.label4, 0);
            this.Controls.SetChildIndex(this.MachineNameTextBox, 0);
            this.Controls.SetChildIndex(this.CopyNameButton, 0);
            this.Controls.SetChildIndex(this.LocalIpCaptionLabel, 0);
            this.Controls.SetChildIndex(this.LocalIpTextBox, 0);
            this.Controls.SetChildIndex(this.CopyIpButton, 0);
            this.Controls.SetChildIndex(this.panel1, 0);
            this.Controls.SetChildIndex(this.StatusLabel, 0);
            this.Controls.SetChildIndex(this.EnterSettingsButton, 0);
            ((System.ComponentModel.ISupportInitialize)(this.EnterSettingsButton)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Panel panel2;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.TextBox SecurityCodeTextBox;
        private System.Windows.Forms.Button CopyKeyButton;
        private System.Windows.Forms.Button RegenerateKeyButton;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.TextBox MachineNameTextBox;
        private System.Windows.Forms.Button CopyNameButton;
        private System.Windows.Forms.Label LocalIpCaptionLabel;
        private System.Windows.Forms.TextBox LocalIpTextBox;
        private System.Windows.Forms.Button CopyIpButton;
        private System.Windows.Forms.Panel panel1;
        private System.Windows.Forms.Label StatusLabel;
        private ImageButton EnterSettingsButton;
    }
}
