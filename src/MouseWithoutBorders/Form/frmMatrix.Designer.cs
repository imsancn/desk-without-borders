// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace MouseWithoutBorders
{
    partial class FrmMatrix
    {
        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                MouseWithoutBorders.Theme.ThemeManager.ThemeChanged -= OnThemeChanged;

                if (helperTimer != null)
                {
                    helperTimer.Stop();
                    helperTimer.Dispose();
                    helperTimer = null;
                }

                _appIcon?.Dispose();
                _appIcon = null;

                components?.Dispose();
            }

            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.toolTip = new System.Windows.Forms.ToolTip(this.components);
            this.toolTipManual = new System.Windows.Forms.ToolTip(this.components);
            this.SuspendLayout();
            //
            // toolTip
            //
            this.toolTip.AutomaticDelay = 250;
            this.toolTip.AutoPopDelay = 7000;
            this.toolTip.InitialDelay = 250;
            this.toolTip.ReshowDelay = 50;
            this.toolTip.ToolTipIcon = System.Windows.Forms.ToolTipIcon.Info;
            this.toolTip.ToolTipTitle = "桌无界";
            //
            // toolTipManual
            //
            this.toolTipManual.ToolTipTitle = "桌无界";
            //
            // FrmMatrix
            //
            this.AllowDrop = true;
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.ClientSize = new System.Drawing.Size(940, 640);
            this.DoubleBuffered = true;
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.MinimumSize = new System.Drawing.Size(840, 580);
            this.Name = "FrmMatrix";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "桌无界 (Desk without Borders)";
            this.DragDrop += new System.Windows.Forms.DragEventHandler(this.Form_DragDrop);
            this.DragEnter += new System.Windows.Forms.DragEventHandler(this.Form_DragEnter);
            this.DragLeave += new System.EventHandler(this.FrmMatrix_DragLeave);
            this.DragOver += new System.Windows.Forms.DragEventHandler(this.Form_DragOver);
            this.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.FrmMatrix_FormClosed);
            this.Load += new System.EventHandler(this.FrmMatrix_Load);
            this.Resize += new System.EventHandler(this.FrmMatrix_Resize);
            this.Shown += new System.EventHandler(this.FrmMatrix_Shown);
            this.ResumeLayout(false);
        }

        #endregion

        private System.ComponentModel.IContainer components = null;
        private System.Windows.Forms.ToolTip toolTip;
        private System.Windows.Forms.ToolTip toolTipManual;
        private System.Drawing.Icon _appIcon;
    }
}
