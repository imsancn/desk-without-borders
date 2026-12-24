using MouseWithoutBorders.Controls.Fluent;

namespace MouseWithoutBorders
{
    partial class SetupPage3a
    {
        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            const System.Windows.Forms.AnchorStyles topWide = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;

            this.SuspendLayout();
            //
            // Header
            //
            this.titleLabel = this.MakeLabel("Connecting to Server", 15.5F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(116, 10, 308, 32), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide);
            this.titleLabel.Name = "titleLabel";
            this.TargetLabel = this.MakeLabel("Establishing an encrypted connection", 9.25F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(28, 44, 484, 22), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Muted, false, topWide);
            this.TargetLabel.AutoEllipsis = true;
            this.TargetLabel.Name = "TargetLabel";
            //
            // Connecting status card
            //
            this.connectingCard = this.MakeCard(new System.Drawing.Rectangle(28, 84, 484, 168), true);
            this.connectingCard.Name = "connectingCard";

            this.progressBar = new ConnectingProgressIndicator
            {
                Name = "progressBar",
                Bounds = this.S(new System.Drawing.Rectangle(44, 26, 396, 46)),
                Anchor = topWide,
            };
            this.connectingCard.Controls.Add(this.progressBar);

            this.labelStatus = this.MakeLabel("Establishing secure connection...", 10F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(20, 86, 444, 34), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide, this.connectingCard);
            this.labelStatus.Name = "labelStatus";
            this.elapsedLabel = this.MakeLabel("Elapsed 0s / 12s", 8.75F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(20, 124, 444, 24), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Muted, false, topWide, this.connectingCard);
            this.elapsedLabel.Name = "elapsedLabel";
            //
            // Feature preview strip card
            //
            this.featureCard = this.MakeCard(new System.Drawing.Rectangle(28, 272, 484, 134), true);
            this.featureCard.Name = "featureCard";
            this.featureCaptionLabel = this.MakeLabel("Available once connected", 8.75F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(16, 12, 452, 20), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Muted, false, topWide, this.featureCard);
            this.featureCaptionLabel.Name = "featureCaptionLabel";

            this.featureStrip = new FeaturePreviewStrip
            {
                Name = "featureStrip",
                Bounds = this.S(new System.Drawing.Rectangle(16, 38, 452, 82)),
                Anchor = topWide,
            };
            this.featureCard.Controls.Add(this.featureStrip);
            //
            // Bottom message line
            //
            this.MessageLabel = this.MakeLabel(string.Empty, 9F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(28, 418, 484, 24), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Muted, false, topWide);
            this.MessageLabel.Name = "MessageLabel";
            //
            // SetupPage3a
            //
            this.Name = "SetupPage3a";
            this.ResumeLayout(false);
        }

        private System.Windows.Forms.Label titleLabel;
        private System.Windows.Forms.Label TargetLabel;
        private FluentCard connectingCard;
        private ConnectingProgressIndicator progressBar;
        private System.Windows.Forms.Label labelStatus;
        private System.Windows.Forms.Label elapsedLabel;
        private FluentCard featureCard;
        private System.Windows.Forms.Label featureCaptionLabel;
        private FeaturePreviewStrip featureStrip;
        private System.Windows.Forms.Label MessageLabel;
    }
}
