using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    partial class SettingsFormPage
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

            if (disposing)
            {
                foreach (System.Drawing.Font font in _ownedFonts)
                {
                    font.Dispose();
                }

                _ownedFonts.Clear();
            }
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.BackButton = new FluentButton();
            this.SuspendLayout();
            //
            // BackButton
            //
            this.BackButton.GlyphText = "←";
            this.BackButton.Bounds = this.S(new System.Drawing.Rectangle(24, 12, 88, 30));
            this.BackButton.Name = "BackButton";
            this.BackButton.TabIndex = 0;
            this.BackButton.Text = "Back";
            this.BackButton.Variant = FluentButtonVariant.Subtle;
            this.BackButton.Visible = false;
            this.BackButton.Click += new System.EventHandler(this.BackButton_Click);
            //
            // SettingsFormPage
            //
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.BackColor = ThemeManager.Current.WindowBg;
            this.Controls.Add(this.BackButton);
            this.DoubleBuffered = true;
            this.Name = "SettingsFormPage";
            this.Size = this.S(new System.Drawing.Size(540, 472));
            this.ResumeLayout(false);
        }

        #endregion

        private FluentButton BackButton;
    }
}
