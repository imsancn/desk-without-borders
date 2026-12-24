using MouseWithoutBorders.Controls.Fluent;

namespace MouseWithoutBorders
{
    partial class SetupPage2b
    {
        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            const System.Windows.Forms.AnchorStyles topWide = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            const System.Windows.Forms.AnchorStyles topRight = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;

            this.SuspendLayout();
            //
            // Header
            //
            this.titleLabel = this.MakeLabel("Show Local Key", 15.5F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(120, 10, 300, 32), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide);
            this.titleLabel.Name = "titleLabel";
            this.subtitleLabel = this.MakeLabel("On the other PC, choose \"Enter Key\" and fill in the details below", 9F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(28, 46, 484, 22), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Muted, false, topWide);
            this.subtitleLabel.Name = "subtitleLabel";
            //
            // Key card
            //
            this.keyCard = this.MakeCard(new System.Drawing.Rectangle(28, 76, 484, 78), true);
            this.keyCard.Name = "keyCard";
            this.keyCaptionLabel = this.MakeLabel("Security Key (case-sensitive)", 9F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(16, 10, 452, 18), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Text, false, topWide, this.keyCard);
            this.keyCaptionLabel.Name = "keyCaptionLabel";
            this.SecurityCodeTextBox = this.MakeTextBox(new System.Drawing.Rectangle(16, 32, 266, 34), 10.5F, true, System.Drawing.FontStyle.Bold, true, topWide, this.keyCard);
            this.SecurityCodeTextBox.Name = "SecurityCodeTextBox";
            this.CopyKeyButton = this.MakeButton("Copy", FluentButtonVariant.Secondary, new System.Drawing.Rectangle(290, 32, 74, 34), this.CopyKeyButtonClick, topRight, 0F, System.Drawing.FontStyle.Regular, this.keyCard);
            this.CopyKeyButton.Name = "CopyKeyButton";
            this.RegenerateKeyButton = this.MakeButton("Regenerate", FluentButtonVariant.Primary, new System.Drawing.Rectangle(372, 32, 96, 34), this.RegenerateKeyButtonClick, topRight, 0F, System.Drawing.FontStyle.Regular, this.keyCard);
            this.RegenerateKeyButton.Name = "RegenerateKeyButton";
            //
            // Machine name card
            //
            this.nameCard = this.MakeCard(new System.Drawing.Rectangle(28, 164, 484, 78), true);
            this.nameCard.Name = "nameCard";
            this.nameCaptionLabel = this.MakeLabel("This PC Name", 9F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(16, 10, 452, 18), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Text, false, topWide, this.nameCard);
            this.nameCaptionLabel.Name = "nameCaptionLabel";
            this.MachineNameTextBox = this.MakeTextBox(new System.Drawing.Rectangle(16, 32, 370, 34), 10F, false, System.Drawing.FontStyle.Regular, true, topWide, this.nameCard);
            this.MachineNameTextBox.Name = "MachineNameTextBox";
            this.CopyNameButton = this.MakeButton("Copy", FluentButtonVariant.Secondary, new System.Drawing.Rectangle(394, 32, 74, 34), this.CopyNameButtonClick, topRight, 0F, System.Drawing.FontStyle.Regular, this.nameCard);
            this.CopyNameButton.Name = "CopyNameButton";
            //
            // Local IP card
            //
            this.ipCard = this.MakeCard(new System.Drawing.Rectangle(28, 252, 484, 78), true);
            this.ipCard.Name = "ipCard";
            this.ipCaptionLabel = this.MakeLabel("LAN IPv4 Address (fallback if hostname fails)", 9F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(16, 10, 452, 18), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Text, false, topWide, this.ipCard);
            this.ipCaptionLabel.Name = "ipCaptionLabel";
            this.LocalIpTextBox = this.MakeTextBox(new System.Drawing.Rectangle(16, 32, 370, 34), 10F, true, System.Drawing.FontStyle.Regular, true, topWide, this.ipCard);
            this.LocalIpTextBox.Name = "LocalIpTextBox";
            this.CopyIpButton = this.MakeButton("Copy", FluentButtonVariant.Secondary, new System.Drawing.Rectangle(394, 32, 74, 34), this.CopyIpButtonClick, topRight, 0F, System.Drawing.FontStyle.Regular, this.ipCard);
            this.CopyIpButton.Name = "CopyIpButton";
            //
            // Live status banner
            //
            this.StatusCard = this.MakeCard(new System.Drawing.Rectangle(28, 344, 484, 60), true);
            this.StatusCard.Name = "StatusCard";
            this.StatusLabel = this.MakeLabel(string.Empty, 9.25F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(16, 6, 452, 48), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide, this.StatusCard);
            this.StatusLabel.Name = "StatusLabel";
            this.SetBanner(this.StatusCard, this.StatusLabel, WizardBannerKind.Info);
            //
            // Bottom action
            //
            this.EnterSettingsButton = this.MakeButton("Skip & Open Settings", FluentButtonVariant.Secondary, new System.Drawing.Rectangle(302, 418, 210, 38), this.EnterSettingsButtonClick, topRight);
            this.EnterSettingsButton.Name = "EnterSettingsButton";
            //
            // SetupPage2b
            //
            this.Name = "SetupPage2b";
            this.ResumeLayout(false);
        }

        private System.Windows.Forms.Label titleLabel;
        private System.Windows.Forms.Label subtitleLabel;
        private FluentCard keyCard;
        private System.Windows.Forms.Label keyCaptionLabel;
        private FluentTextBox SecurityCodeTextBox;
        private FluentButton CopyKeyButton;
        private FluentButton RegenerateKeyButton;
        private FluentCard nameCard;
        private System.Windows.Forms.Label nameCaptionLabel;
        private FluentTextBox MachineNameTextBox;
        private FluentButton CopyNameButton;
        private FluentCard ipCard;
        private System.Windows.Forms.Label ipCaptionLabel;
        private FluentTextBox LocalIpTextBox;
        private FluentButton CopyIpButton;
        private FluentCard StatusCard;
        private System.Windows.Forms.Label StatusLabel;
        private FluentButton EnterSettingsButton;
    }
}
