using MouseWithoutBorders.Controls.Fluent;

namespace MouseWithoutBorders
{
    partial class SetupPage2a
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
            this.headerTitleLabel = this.MakeLabel("Enter Key", 15.5F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(116, 10, 308, 32), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide);
            this.headerTitleLabel.Name = "headerTitleLabel";
            //
            // Message / error card
            //
            this.messageCard = this.MakeCard(new System.Drawing.Rectangle(28, 48, 484, 88), true);
            this.messageCard.Name = "messageCard";
            this.headerDescriptionLabel = this.MakeLabel(string.Empty, 8.75F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(16, 7, 452, 74), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Text, false, topWide, this.messageCard);
            this.headerDescriptionLabel.Name = "headerDescriptionLabel";
            this.SetBanner(this.messageCard, this.headerDescriptionLabel, WizardBannerKind.Info);
            //
            // Form card
            //
            this.formCard = this.MakeCard(new System.Drawing.Rectangle(28, 148, 484, 236), true);
            this.formCard.Name = "formCard";

            this.keyCaptionLabel = this.MakeLabel("Security Key (case-sensitive)", 9.5F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(16, 14, 280, 22), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Text, false, topWide, this.formCard);
            this.keyCaptionLabel.Name = "keyCaptionLabel";
            this.PasteKeyButton = this.MakeButton("Paste Key", FluentButtonVariant.Subtle, new System.Drawing.Rectangle(372, 10, 96, 28), this.PasteKeyButtonClick, topRight, 8.75F, System.Drawing.FontStyle.Regular, this.formCard);
            this.PasteKeyButton.Name = "PasteKeyButton";
            this.SecurityCodeField = this.MakeTextBox(new System.Drawing.Rectangle(16, 42, 452, 36), 10.5F, true, System.Drawing.FontStyle.Regular, false, topWide, this.formCard);
            this.SecurityCodeField.Name = "SecurityCodeField";
            this.SecurityCodeField.MaxLength = 64;
            this.SecurityCodeField.PlaceholderText = "Paste the security key from the server";
            this.SecurityCodeField.TextChanged += new System.EventHandler(this.SecurityCodeFieldFieldTextChanged);
            this.SecurityCodeField.KeyDown += new System.Windows.Forms.KeyEventHandler(this.FieldKeyDown);
            this.KeyHintLabel = this.MakeLabel(string.Empty, 8.5F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(16, 82, 452, 30), System.Drawing.ContentAlignment.TopLeft, WizardLabelRole.Muted, false, topWide, this.formCard);
            this.KeyHintLabel.Name = "KeyHintLabel";

            this.formDivider = this.MakeDivider(new System.Drawing.Rectangle(16, 118, 452, 1), this.formCard);
            this.formDivider.Name = "formDivider";

            this.hostCaptionLabel = this.MakeLabel("Server PC Name (or LAN IP Address)", 9.5F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(16, 130, 452, 22), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Text, false, topWide, this.formCard);
            this.hostCaptionLabel.Name = "hostCaptionLabel";
            this.ComputerNameField = this.MakeTextBox(new System.Drawing.Rectangle(16, 158, 452, 36), 10.5F, false, System.Drawing.FontStyle.Regular, false, topWide, this.formCard);
            this.ComputerNameField.Name = "ComputerNameField";
            this.ComputerNameField.MaxLength = 255;
            this.ComputerNameField.PlaceholderText = "e.g., DESKTOP-ABC123 or 192.168.1.100";
            this.ComputerNameField.TextChanged += new System.EventHandler(this.ComputerNameFieldFieldTextChanged);
            this.ComputerNameField.KeyDown += new System.Windows.Forms.KeyEventHandler(this.FieldKeyDown);
            this.hostHintLabel = this.MakeLabel("The server PC name will be resolved automatically after connecting", 8.5F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(16, 198, 452, 26), System.Drawing.ContentAlignment.TopLeft, WizardLabelRole.Muted, false, topWide, this.formCard);
            this.hostHintLabel.Name = "hostHintLabel";
            //
            // Submit button
            //
            this.LinkButton = this.MakeButton("Connect", FluentButtonVariant.Primary, new System.Drawing.Rectangle(28, 398, 484, 46), this.LinkButtonClick, topWide, 10.5F, System.Drawing.FontStyle.Bold);
            this.LinkButton.Name = "LinkButton";
            this.LinkButton.Enabled = false;
            //
            // SetupPage2a
            //
            this.Name = "SetupPage2a";
            this.ResumeLayout(false);
        }

        private System.Windows.Forms.Label headerTitleLabel;
        private FluentCard messageCard;
        private System.Windows.Forms.Label headerDescriptionLabel;
        private FluentCard formCard;
        private System.Windows.Forms.Label keyCaptionLabel;
        private FluentButton PasteKeyButton;
        private FluentTextBox SecurityCodeField;
        private System.Windows.Forms.Label KeyHintLabel;
        private System.Windows.Forms.Panel formDivider;
        private System.Windows.Forms.Label hostCaptionLabel;
        private FluentTextBox ComputerNameField;
        private System.Windows.Forms.Label hostHintLabel;
        private FluentButton LinkButton;
    }
}
