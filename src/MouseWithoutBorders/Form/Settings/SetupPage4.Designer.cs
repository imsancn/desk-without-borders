using MouseWithoutBorders.Controls.Fluent;

namespace MouseWithoutBorders
{
    partial class SetupPage4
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
            // Success badge
            //
            this.successBadge = new WizardSuccessBadge
            {
                Name = "successBadge",
                Bounds = this.S(new System.Drawing.Rectangle(222, 28, 96, 96)),
                Anchor = System.Windows.Forms.AnchorStyles.Top,
            };
            this.Controls.Add(this.successBadge);
            //
            // Title
            //
            this.label1 = this.MakeLabel("Paired Successfully!", 18F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(28, 140, 484, 38), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide);
            this.label1.Name = "label1";
            //
            // Summary card
            //
            this.summaryCard = this.MakeCard(new System.Drawing.Rectangle(28, 196, 484, 152), true);
            this.summaryCard.Name = "summaryCard";
            this.label5 = this.MakeLabel("Almost done...", 10.5F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(20, 18, 444, 30), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Success, false, topWide, this.summaryCard);
            this.label5.AutoEllipsis = true;
            this.label5.Name = "label5";
            this.summaryDivider = this.MakeDivider(new System.Drawing.Rectangle(20, 58, 444, 1), this.summaryCard);
            this.summaryDivider.Name = "summaryDivider";
            this.detailLabel = this.MakeLabel(string.Empty, 9F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(24, 68, 436, 72), System.Drawing.ContentAlignment.MiddleLeft, WizardLabelRole.Muted, false, topWide, this.summaryCard);
            this.detailLabel.Name = "detailLabel";
            //
            // Action button
            //
            this.NextButton = this.MakeButton("Next", FluentButtonVariant.Primary, new System.Drawing.Rectangle(28, 386, 484, 46), this.NextButtonClick, topWide, 10.5F, System.Drawing.FontStyle.Bold);
            this.NextButton.Name = "NextButton";
            //
            // SetupPage4
            //
            this.Name = "SetupPage4";
            this.ResumeLayout(false);
        }

        private WizardSuccessBadge successBadge;
        private System.Windows.Forms.Label label1;
        private FluentCard summaryCard;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.Panel summaryDivider;
        private System.Windows.Forms.Label detailLabel;
        private FluentButton NextButton;
    }
}
