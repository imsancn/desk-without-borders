using System.Windows.Forms;

namespace MouseWithoutBorders
{
    partial class SetupPage3a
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
            this.TargetLabel = new System.Windows.Forms.Label();
            this.panel2 = new System.Windows.Forms.Panel();
            this.MessageLabel = new System.Windows.Forms.Label();
            this.ExamplePicture = new System.Windows.Forms.PictureBox();
            this.labelStatus = new System.Windows.Forms.Label();
            ((System.ComponentModel.ISupportInitialize)(this.ExamplePicture)).BeginInit();
            this.SuspendLayout();
            //
            // label1
            //
            this.label1.Font = new System.Drawing.Font("Microsoft YaHei UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label1.ForeColor = System.Drawing.Color.White;
            this.label1.Location = new System.Drawing.Point(68, 22);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(317, 46);
            this.label1.TabIndex = 2;
            this.label1.Text = "正在连接服务端";
            this.label1.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // TargetLabel
            //
            this.TargetLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.TargetLabel.ForeColor = System.Drawing.Color.FromArgb(225, 242, 255);
            this.TargetLabel.Location = new System.Drawing.Point(36, 72);
            this.TargetLabel.Name = "TargetLabel";
            this.TargetLabel.Size = new System.Drawing.Size(381, 28);
            this.TargetLabel.TabIndex = 3;
            this.TargetLabel.Text = "正在与服务端建立加密连接";
            this.TargetLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // panel2
            //
            this.panel2.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
                        | System.Windows.Forms.AnchorStyles.Right)));
            this.panel2.BackColor = System.Drawing.Color.White;
            this.panel2.Location = new System.Drawing.Point(36, 110);
            this.panel2.Name = "panel2";
            this.panel2.Size = new System.Drawing.Size(381, 1);
            this.panel2.TabIndex = 2;
            //
            // MessageLabel
            //
            this.MessageLabel.Font = new System.Drawing.Font("Microsoft YaHei UI", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.MessageLabel.ForeColor = System.Drawing.Color.White;
            this.MessageLabel.Location = new System.Drawing.Point(36, 146);
            this.MessageLabel.Name = "MessageLabel";
            this.MessageLabel.Size = new System.Drawing.Size(381, 30);
            this.MessageLabel.TabIndex = 4;
            this.MessageLabel.Text = "跨屏幕复制与粘贴";
            this.MessageLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // ExamplePicture
            //
            this.ExamplePicture.Image = global::MouseWithoutBorders.Properties.Images.copy_paste_example;
            this.ExamplePicture.Location = new System.Drawing.Point(101, 200);
            this.ExamplePicture.Name = "ExamplePicture";
            this.ExamplePicture.Size = new System.Drawing.Size(251, 79);
            this.ExamplePicture.TabIndex = 7;
            this.ExamplePicture.TabStop = false;
            //
            // labelStatus
            //
            this.labelStatus.Font = new System.Drawing.Font("Microsoft YaHei UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.labelStatus.ForeColor = System.Drawing.Color.White;
            this.labelStatus.Location = new System.Drawing.Point(24, 340);
            this.labelStatus.Name = "labelStatus";
            this.labelStatus.Size = new System.Drawing.Size(405, 56);
            this.labelStatus.TabIndex = 8;
            this.labelStatus.Text = "正在连接...";
            this.labelStatus.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            //
            // SetupPage3a
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.DodgerBlue;
            this.Controls.Add(this.labelStatus);
            this.Controls.Add(this.ExamplePicture);
            this.Controls.Add(this.MessageLabel);
            this.Controls.Add(this.panel2);
            this.Controls.Add(this.TargetLabel);
            this.Controls.Add(this.label1);
            this.DoubleBuffered = true;
            this.Name = "SetupPage3a";
            this.Size = new System.Drawing.Size(453, 438);
            this.Controls.SetChildIndex(this.label1, 0);
            this.Controls.SetChildIndex(this.TargetLabel, 0);
            this.Controls.SetChildIndex(this.panel2, 0);
            this.Controls.SetChildIndex(this.MessageLabel, 0);
            this.Controls.SetChildIndex(this.ExamplePicture, 0);
            this.Controls.SetChildIndex(this.labelStatus, 0);
            ((System.ComponentModel.ISupportInitialize)(this.ExamplePicture)).EndInit();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Label TargetLabel;
        private System.Windows.Forms.Panel panel2;
        private System.Windows.Forms.Label MessageLabel;
        private System.Windows.Forms.PictureBox ExamplePicture;
        private System.Windows.Forms.Label labelStatus;
    }
}
