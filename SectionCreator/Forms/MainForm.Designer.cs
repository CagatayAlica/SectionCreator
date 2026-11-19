namespace SectionCreator
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            this.sectionPanel1 = new SectionCreator.SectionPanel();
            this.SuspendLayout();
            // 
            // sectionPanel1
            // 
            this.sectionPanel1.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.sectionPanel1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.sectionPanel1.Location = new System.Drawing.Point(0, 0);
            this.sectionPanel1.Name = "sectionPanel1";
            this.sectionPanel1.Size = new System.Drawing.Size(1215, 545);
            this.sectionPanel1.TabIndex = 0;
            // 
            // MainForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.ClientSize = new System.Drawing.Size(1207, 545);
            this.Controls.Add(this.sectionPanel1);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.Name = "MainForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Section Creator";
            this.ResumeLayout(false);

        }

        #endregion

        private SectionPanel sectionPanel1;
    }
}
