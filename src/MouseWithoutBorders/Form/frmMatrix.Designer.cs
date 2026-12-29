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
                MouseWithoutBorders.Localization.LanguageManager.LanguageChanged -= OnLanguageChanged;

                if (helperTimer != null)
                {
                    helperTimer.Stop();
                    helperTimer.Dispose();
                    helperTimer = null;
                }

                if (_logSearchTimer != null)
                {
                    _logSearchTimer.Stop();
                    _logSearchTimer.Dispose();
                    _logSearchTimer = null;
                }

                if (_pollingUiTimer != null)
                {
                    _pollingUiTimer.Stop();
                    _pollingUiTimer.Dispose();
                    _pollingUiTimer = null;
                }

                _toast?.Dispose();
                _toast = null;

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
            this.SuspendLayout();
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
            this.Text = "Desk without Borders";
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
        private System.Drawing.Icon _appIcon;
    }
}
