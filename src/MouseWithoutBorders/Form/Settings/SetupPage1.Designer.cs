using MouseWithoutBorders.Controls.Fluent;

namespace MouseWithoutBorders
{
    partial class SetupPage1
    {
        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.SuspendLayout();
            //
            // titleLabel / subtitleLabel
            //
            this.titleLabel = this.MakeLabel("Quick Pair PC", 17F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(0, 14, 540, 34), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
            this.titleLabel.Name = "titleLabel";
            this.subtitleLabel = this.MakeLabel("Enter the peer's LAN IP to pair without copying keys", 9.25F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(0, 50, 540, 22), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Muted, false, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
            this.subtitleLabel.Name = "subtitleLabel";
            //
            // localInfoCard
            //
            this.localInfoCard = this.MakeCard(new System.Drawing.Rectangle(28, 84, 484, 96), true);
            this.localInfoCard.Name = "localInfoCard";
            this.localInfoCaptionLabel = this.MakeLabel("This PC (share with peer to pair)", 8.75F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(16, 10, 320, 18), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Muted, false, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left, this.localInfoCard);
            this.localInfoCaptionLabel.Name = "localInfoCaptionLabel";
            this.listeningStatusLabel = this.MakeLabel("○ Starting...", 8.75F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(340, 10, 128, 18), System.Drawing.ContentAlignment.MiddleRight, WizardLabelRole.Warn, false, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right, this.localInfoCard);
            this.listeningStatusLabel.Name = "listeningStatusLabel";
            this.localNameLabel = this.MakeLabel(string.Empty, 10F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(16, 34, 340, 22), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Text, false, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right, this.localInfoCard);
            this.localNameLabel.AutoEllipsis = true;
            this.localNameLabel.Name = "localNameLabel";
            this.localIpLabel = this.MakeLabel(string.Empty, 10.5F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(16, 58, 340, 24), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Accent, true, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right, this.localInfoCard);
            this.localIpLabel.AutoEllipsis = true;
            this.localIpLabel.Name = "localIpLabel";
            this.copyIpButton = this.MakeButton("Copy IP", FluentButtonVariant.Secondary, new System.Drawing.Rectangle(368, 46, 100, 34), this.CopyIpButtonClick, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right, 0F, System.Drawing.FontStyle.Regular, this.localInfoCard);
            this.copyIpButton.Name = "copyIpButton";
            //
            // target section
            //
            this.targetCaptionLabel = this.MakeLabel("Enter peer PC's LAN IP address to pair", 9.5F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(28, 196, 484, 22), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Text, false, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
            this.targetCaptionLabel.Name = "targetCaptionLabel";
            this.TargetIpField = this.MakeTextBox(new System.Drawing.Rectangle(28, 222, 484, 38), 11F);
            this.TargetIpField.Name = "TargetIpField";
            this.TargetIpField.PlaceholderText = "e.g., 192.168.1.108 or PC name";
            this.TargetIpField.MaxLength = 255;
            this.TargetIpField.TextChanged += new System.EventHandler(this.TargetIpFieldTextChanged);
            this.TargetIpField.KeyDown += new System.Windows.Forms.KeyEventHandler(this.TargetIpFieldKeyDown);
            this.IpHintLabel = this.MakeLabel(string.Empty, 8.75F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(28, 264, 484, 36), System.Drawing.ContentAlignment.TopLeft, WizardLabelRole.Muted, false, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
            this.IpHintLabel.Name = "IpHintLabel";
            this.StartPairButton = this.MakeButton("Start Pairing", FluentButtonVariant.Success, new System.Drawing.Rectangle(28, 308, 484, 44), this.StartPairButtonClick, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right, 11F, System.Drawing.FontStyle.Bold);
            this.StartPairButton.Name = "StartPairButton";
            //
            // other methods
            //
            this.otherDivider = this.MakeDivider(new System.Drawing.Rectangle(28, 372, 484, 1));
            this.otherDivider.Name = "otherDivider";
            this.otherCaptionLabel = this.MakeLabel("Other methods (manual key):", 8.75F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(28, 382, 484, 20), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Muted, false, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right);
            this.otherCaptionLabel.Name = "otherCaptionLabel";
            this.showKeyButton = this.MakeButton("Show Local Key", FluentButtonVariant.Secondary, new System.Drawing.Rectangle(28, 408, 154, 36), this.ShowKeyButtonClick);
            this.showKeyButton.Name = "showKeyButton";
            this.inputKeyButton = this.MakeButton("Enter Key", FluentButtonVariant.Secondary, new System.Drawing.Rectangle(193, 408, 154, 36), this.InputKeyButtonClick);
            this.inputKeyButton.Name = "inputKeyButton";
            this.skipToMainButton = this.MakeButton("Skip for Now", FluentButtonVariant.Subtle, new System.Drawing.Rectangle(358, 408, 154, 36), this.SkipToMainButtonClick, System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right);
            this.skipToMainButton.Name = "skipToMainButton";
            //
            // SetupPage1
            //
            this.Name = "SetupPage1";
            this.ResumeLayout(false);
        }

        private System.Windows.Forms.Label titleLabel;
        private System.Windows.Forms.Label subtitleLabel;
        private FluentCard localInfoCard;
        private System.Windows.Forms.Label localInfoCaptionLabel;
        private System.Windows.Forms.Label listeningStatusLabel;
        private System.Windows.Forms.Label localNameLabel;
        private System.Windows.Forms.Label localIpLabel;
        private FluentButton copyIpButton;
        private System.Windows.Forms.Label targetCaptionLabel;
        private FluentTextBox TargetIpField;
        private System.Windows.Forms.Label IpHintLabel;
        private FluentButton StartPairButton;
        private System.Windows.Forms.Panel otherDivider;
        private System.Windows.Forms.Label otherCaptionLabel;
        private FluentButton showKeyButton;
        private FluentButton inputKeyButton;
        private FluentButton skipToMainButton;
    }
}
