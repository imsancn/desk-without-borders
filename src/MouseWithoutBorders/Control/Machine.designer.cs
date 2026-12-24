// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace MouseWithoutBorders
{
    partial class Machine
    {
        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                contextMenu?.Dispose();
                components?.Dispose();
            }

            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.textBoxName = new System.Windows.Forms.TextBox();
            this.toolTipHelp = new MouseWithoutBorders.Controls.Fluent.FluentToolTip(this.components);
            this.SuspendLayout();
            //
            // textBoxName
            //
            this.textBoxName.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.textBoxName.Location = new System.Drawing.Point(10, 74);
            this.textBoxName.MaxLength = 63;
            this.textBoxName.Name = "textBoxName";
            this.textBoxName.Size = new System.Drawing.Size(136, 18);
            this.textBoxName.TabIndex = 0;
            this.textBoxName.TextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            this.textBoxName.Visible = false;
            this.textBoxName.KeyDown += new System.Windows.Forms.KeyEventHandler(this.TextBoxName_KeyDown);
            this.textBoxName.Leave += new System.EventHandler(this.TextBoxName_Leave);
            this.textBoxName.TextChanged += new System.EventHandler(this.TextBoxName_TextChanged);
            //
            // toolTipHelp
            //
            this.toolTipHelp.AutomaticDelay = 350;
            this.toolTipHelp.AutoPopDelay = 6000;
            //
            // Machine
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.Controls.Add(this.textBoxName);
            this.DoubleBuffered = true;
            this.Name = "Machine";
            this.Size = new System.Drawing.Size(156, 132);
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        #endregion

        private System.ComponentModel.IContainer components = null;
        private System.Windows.Forms.TextBox textBoxName;
        private MouseWithoutBorders.Controls.Fluent.FluentToolTip toolTipHelp;
        private System.Windows.Forms.ContextMenuStrip contextMenu;
    }
}
