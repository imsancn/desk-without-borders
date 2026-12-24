using MouseWithoutBorders.Controls.Fluent;

namespace MouseWithoutBorders
{
    partial class SetupPage5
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
            this.titleLabel = this.MakeLabel("设置已完成", 18F, System.Drawing.FontStyle.Bold, new System.Drawing.Rectangle(28, 140, 484, 38), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide);
            this.titleLabel.Name = "titleLabel";
            //
            // Summary card
            //
            this.summaryCard = this.MakeCard(new System.Drawing.Rectangle(28, 196, 484, 152), true);
            this.summaryCard.Name = "summaryCard";
            this.label2 = this.MakeLabel(string.Empty, 9.5F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(22, 16, 440, 74), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Text, false, topWide, this.summaryCard);
            this.label2.Name = "label2";
            this.summaryDivider = this.MakeDivider(new System.Drawing.Rectangle(20, 96, 444, 1), this.summaryCard);
            this.summaryDivider.Name = "summaryDivider";
            this.tipLabel = this.MakeLabel("提示：可随时从系统托盘图标打开主控制中心或重新运行配对向导", 8.5F, System.Drawing.FontStyle.Regular, new System.Drawing.Rectangle(20, 106, 444, 34), System.Drawing.ContentAlignment.MiddleCenter, WizardLabelRole.Muted, false, topWide, this.summaryCard);
            this.tipLabel.Name = "tipLabel";
            //
            // Action button
            //
            this.DoneButton = this.MakeButton("完成并进入主控制中心", FluentButtonVariant.Success, new System.Drawing.Rectangle(28, 386, 484, 46), this.DoneButtonClick, topWide, 10.5F, System.Drawing.FontStyle.Bold);
            this.DoneButton.Name = "DoneButton";
            //
            // SetupPage5
            //
            this.Name = "SetupPage5";
            this.ResumeLayout(false);
        }

        private WizardSuccessBadge successBadge;
        private System.Windows.Forms.Label titleLabel;
        private FluentCard summaryCard;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.Panel summaryDivider;
        private System.Windows.Forms.Label tipLabel;
        private FluentButton DoneButton;
    }
}
