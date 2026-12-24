using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    partial class SettingsForm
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
            if (disposing)
            {
                ThemeManager.ThemeChanged -= OnThemeChanged;
            }

            if (disposing && (components != null))
            {
                components.Dispose();
            }

            base.Dispose(disposing);

            if (disposing)
            {
                _appIcon?.Dispose();
                _appIcon = null;
            }
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this._header = new WizardHeader();
            this.contentPanel = new System.Windows.Forms.Panel();
            this.toolTipManual = new System.Windows.Forms.ToolTip(this.components);
            this.SuspendLayout();
            //
            // _header
            //
            this._header.Dock = System.Windows.Forms.DockStyle.Top;
            this._header.Name = "_header";
            this._header.Size = new System.Drawing.Size(540, 88);
            this._header.TabIndex = 1;
            //
            // contentPanel
            //
            this.contentPanel.BackColor = ThemeManager.Current.WindowBg;
            this.contentPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this.contentPanel.Name = "contentPanel";
            this.contentPanel.TabIndex = 0;
            //
            // toolTipManual
            //
            this.toolTipManual.ToolTipTitle = "桌无界";
            //
            // SettingsForm
            //
            this._appIcon = DwbIconFactory.CreateAppIcon();
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.BackColor = ThemeManager.Current.WindowBg;
            this.ClientSize = new System.Drawing.Size(540, 560);
            this.Controls.Add(this.contentPanel);
            this.Controls.Add(this._header);
            this.DoubleBuffered = true;
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.Icon = this._appIcon;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.Name = "SettingsForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "桌无界 - 快速配对向导";
            this.TopMost = true;
            this.ResumeLayout(false);
        }

        #endregion

        private WizardHeader _header;
        private System.Windows.Forms.Panel contentPanel;
        private System.Windows.Forms.ToolTip toolTipManual;
        private System.Drawing.Icon _appIcon;
    }
}
