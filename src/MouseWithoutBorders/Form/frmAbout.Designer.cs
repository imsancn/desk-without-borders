namespace MouseWithoutBorders
{
    partial class FrmAbout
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
                DisposeFluentResources();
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
            this.heroCard = new MouseWithoutBorders.FrmAbout.AboutHeroCard();
            this.labelProductName = new System.Windows.Forms.Label();
            this.labelVersion = new System.Windows.Forms.Label();
            this.labelAuthor = new System.Windows.Forms.Label();
            this.linkRepo = new System.Windows.Forms.LinkLabel();
            this.detailsCard = new MouseWithoutBorders.Controls.Fluent.FluentCard();
            this.labelContributorsTitle = new System.Windows.Forms.Label();
            this.labelCopyright = new System.Windows.Forms.Label();
            this.labelCompanyName = new System.Windows.Forms.Label();
            this.textBoxContributors = new MouseWithoutBorders.Controls.Fluent.FluentTextBox();
            this.okButton = new MouseWithoutBorders.Controls.Fluent.FluentButton();
            this.heroCard.SuspendLayout();
            this.detailsCard.SuspendLayout();
            this.SuspendLayout();
            //
            // heroCard
            //
            this.heroCard.Controls.Add(this.linkRepo);
            this.heroCard.Controls.Add(this.labelAuthor);
            this.heroCard.Controls.Add(this.labelVersion);
            this.heroCard.Controls.Add(this.labelProductName);
            this.heroCard.Location = new System.Drawing.Point(20, 20);
            this.heroCard.Name = "heroCard";
            this.heroCard.Size = new System.Drawing.Size(480, 208);
            this.heroCard.TabIndex = 0;
            //
            // labelProductName
            //
            this.labelProductName.AutoEllipsis = true;
            this.labelProductName.BackColor = System.Drawing.Color.Transparent;
            this.labelProductName.Location = new System.Drawing.Point(92, 18);
            this.labelProductName.Name = "labelProductName";
            this.labelProductName.Size = new System.Drawing.Size(372, 28);
            this.labelProductName.TabIndex = 0;
            this.labelProductName.Text = "Desk without Borders";
            this.labelProductName.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // labelVersion
            //
            this.labelVersion.AutoEllipsis = true;
            this.labelVersion.BackColor = System.Drawing.Color.Transparent;
            this.labelVersion.Location = new System.Drawing.Point(92, 46);
            this.labelVersion.Name = "labelVersion";
            this.labelVersion.Size = new System.Drawing.Size(372, 20);
            this.labelVersion.TabIndex = 1;
            this.labelVersion.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // labelAuthor
            //
            this.labelAuthor.AutoEllipsis = true;
            this.labelAuthor.BackColor = System.Drawing.Color.Transparent;
            this.labelAuthor.Location = new System.Drawing.Point(92, 66);
            this.labelAuthor.Name = "labelAuthor";
            this.labelAuthor.Size = new System.Drawing.Size(372, 20);
            this.labelAuthor.TabIndex = 2;
            this.labelAuthor.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // linkRepo
            //
            this.linkRepo.ActiveLinkColor = System.Drawing.Color.FromArgb(0, 90, 158);
            this.linkRepo.AutoSize = false;
            this.linkRepo.BackColor = System.Drawing.Color.Transparent;
            this.linkRepo.Cursor = System.Windows.Forms.Cursors.Hand;
            this.linkRepo.LinkBehavior = System.Windows.Forms.LinkBehavior.HoverUnderline;
            this.linkRepo.Location = new System.Drawing.Point(92, 86);
            this.linkRepo.Name = "linkRepo";
            this.linkRepo.Size = new System.Drawing.Size(372, 20);
            this.linkRepo.TabIndex = 3;
            this.linkRepo.TabStop = true;
            this.linkRepo.Text = "https://github.com/imsancn/desk-without-borders";
            this.linkRepo.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.linkRepo.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.LinkRepo_LinkClicked);
            //
            // detailsCard
            //
            this.detailsCard.Controls.Add(this.textBoxContributors);
            this.detailsCard.Controls.Add(this.labelCompanyName);
            this.detailsCard.Controls.Add(this.labelCopyright);
            this.detailsCard.Controls.Add(this.labelContributorsTitle);
            this.detailsCard.Location = new System.Drawing.Point(20, 240);
            this.detailsCard.Name = "detailsCard";
            this.detailsCard.Size = new System.Drawing.Size(480, 220);
            this.detailsCard.TabIndex = 1;
            //
            // labelContributorsTitle
            //
            this.labelContributorsTitle.BackColor = System.Drawing.Color.Transparent;
            this.labelContributorsTitle.Location = new System.Drawing.Point(16, 12);
            this.labelContributorsTitle.Name = "labelContributorsTitle";
            this.labelContributorsTitle.Size = new System.Drawing.Size(448, 22);
            this.labelContributorsTitle.TabIndex = 0;
            this.labelContributorsTitle.Text = "Contributors & Notes";
            this.labelContributorsTitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // labelCopyright
            //
            this.labelCopyright.AutoEllipsis = true;
            this.labelCopyright.BackColor = System.Drawing.Color.Transparent;
            this.labelCopyright.Location = new System.Drawing.Point(16, 36);
            this.labelCopyright.Name = "labelCopyright";
            this.labelCopyright.Size = new System.Drawing.Size(448, 18);
            this.labelCopyright.TabIndex = 1;
            this.labelCopyright.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // labelCompanyName
            //
            this.labelCompanyName.AutoEllipsis = true;
            this.labelCompanyName.BackColor = System.Drawing.Color.Transparent;
            this.labelCompanyName.Location = new System.Drawing.Point(16, 54);
            this.labelCompanyName.Name = "labelCompanyName";
            this.labelCompanyName.Size = new System.Drawing.Size(448, 18);
            this.labelCompanyName.TabIndex = 2;
            this.labelCompanyName.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // textBoxContributors
            //
            this.textBoxContributors.Location = new System.Drawing.Point(16, 80);
            this.textBoxContributors.Multiline = true;
            this.textBoxContributors.Name = "textBoxContributors";
            this.textBoxContributors.ReadOnly = true;
            this.textBoxContributors.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.textBoxContributors.Size = new System.Drawing.Size(448, 124);
            this.textBoxContributors.TabIndex = 3;
            //
            // okButton
            //
            this.okButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.okButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.okButton.Location = new System.Drawing.Point(400, 472);
            this.okButton.Name = "okButton";
            this.okButton.Size = new System.Drawing.Size(100, 36);
            this.okButton.TabIndex = 2;
            this.okButton.Text = "OK";
            this.okButton.Variant = MouseWithoutBorders.Controls.Fluent.FluentButtonVariant.Primary;
            //
            // FrmAbout
            //
            this.AcceptButton = this.okButton;
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.CancelButton = this.okButton;
            this.ClientSize = new System.Drawing.Size(520, 520);
            this.Controls.Add(this.okButton);
            this.Controls.Add(this.detailsCard);
            this.Controls.Add(this.heroCard);
            this.DoubleBuffered = true;
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.Name = "frmAbout";
            this.Opacity = 1D;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "About Desk without Borders";
            this.TopMost = true;
            this.FormClosed += new System.Windows.Forms.FormClosedEventHandler(this.FrmAbout_FormClosed);
            this.heroCard.ResumeLayout(false);
            this.detailsCard.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion

        private MouseWithoutBorders.FrmAbout.AboutHeroCard heroCard;
        private System.Windows.Forms.Label labelProductName;
        private System.Windows.Forms.Label labelVersion;
        private System.Windows.Forms.Label labelAuthor;
        private System.Windows.Forms.LinkLabel linkRepo;
        private MouseWithoutBorders.Controls.Fluent.FluentCard detailsCard;
        private System.Windows.Forms.Label labelContributorsTitle;
        private System.Windows.Forms.Label labelCopyright;
        private System.Windows.Forms.Label labelCompanyName;
        private MouseWithoutBorders.Controls.Fluent.FluentTextBox textBoxContributors;
        private MouseWithoutBorders.Controls.Fluent.FluentButton okButton;
    }
}
