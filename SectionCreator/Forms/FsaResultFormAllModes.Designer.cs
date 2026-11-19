namespace SectionCreator.Forms
{
    partial class FsaResultFormAllModes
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
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea1 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
            System.Windows.Forms.DataVisualization.Charting.Legend legend1 = new System.Windows.Forms.DataVisualization.Charting.Legend();
            System.Windows.Forms.DataVisualization.Charting.Series series1 = new System.Windows.Forms.DataVisualization.Charting.Series();
            this.Unit = new System.Windows.Forms.Label();
            this.fsaResultUnit = new System.Windows.Forms.ComboBox();
            this.fsaResultCheckAxial = new System.Windows.Forms.CheckBox();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.fsaResultCheckBending_0 = new System.Windows.Forms.CheckBox();
            this.fsaResultCheckBending_90 = new System.Windows.Forms.CheckBox();
            this.fsaResultCheckBending_270 = new System.Windows.Forms.CheckBox();
            this.sigantureCurves = new System.Windows.Forms.DataVisualization.Charting.Chart();
            this.Minimas = new System.Windows.Forms.Label();
            this.fsaResultsMinimaText = new System.Windows.Forms.TextBox();
            this.groupBox1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.sigantureCurves)).BeginInit();
            this.SuspendLayout();
            // 
            // Unit
            // 
            this.Unit.AutoSize = true;
            this.Unit.Location = new System.Drawing.Point(12, 15);
            this.Unit.Name = "Unit";
            this.Unit.Size = new System.Drawing.Size(26, 13);
            this.Unit.TabIndex = 0;
            this.Unit.Text = "Unit";
            // 
            // fsaResultUnit
            // 
            this.fsaResultUnit.FormattingEnabled = true;
            this.fsaResultUnit.Location = new System.Drawing.Point(44, 12);
            this.fsaResultUnit.Name = "fsaResultUnit";
            this.fsaResultUnit.Size = new System.Drawing.Size(126, 21);
            this.fsaResultUnit.TabIndex = 1;
            // 
            // fsaResultCheckAxial
            // 
            this.fsaResultCheckAxial.AutoSize = true;
            this.fsaResultCheckAxial.Location = new System.Drawing.Point(6, 19);
            this.fsaResultCheckAxial.Name = "fsaResultCheckAxial";
            this.fsaResultCheckAxial.Size = new System.Drawing.Size(111, 17);
            this.fsaResultCheckAxial.TabIndex = 2;
            this.fsaResultCheckAxial.Text = "Axial Compression";
            this.fsaResultCheckAxial.UseVisualStyleBackColor = true;
            // 
            // groupBox1
            // 
            this.groupBox1.Controls.Add(this.fsaResultCheckBending_270);
            this.groupBox1.Controls.Add(this.fsaResultCheckBending_90);
            this.groupBox1.Controls.Add(this.fsaResultCheckBending_0);
            this.groupBox1.Controls.Add(this.fsaResultCheckAxial);
            this.groupBox1.Location = new System.Drawing.Point(15, 39);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(270, 114);
            this.groupBox1.TabIndex = 3;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "Load Cases";
            // 
            // fsaResultCheckBending_0
            // 
            this.fsaResultCheckBending_0.AutoSize = true;
            this.fsaResultCheckBending_0.Location = new System.Drawing.Point(6, 42);
            this.fsaResultCheckBending_0.Name = "fsaResultCheckBending_0";
            this.fsaResultCheckBending_0.Size = new System.Drawing.Size(118, 17);
            this.fsaResultCheckBending_0.TabIndex = 3;
            this.fsaResultCheckBending_0.Text = "Bending / 0 degree";
            this.fsaResultCheckBending_0.UseVisualStyleBackColor = true;
            // 
            // fsaResultCheckBending_90
            // 
            this.fsaResultCheckBending_90.AutoSize = true;
            this.fsaResultCheckBending_90.Location = new System.Drawing.Point(6, 65);
            this.fsaResultCheckBending_90.Name = "fsaResultCheckBending_90";
            this.fsaResultCheckBending_90.Size = new System.Drawing.Size(149, 17);
            this.fsaResultCheckBending_90.TabIndex = 4;
            this.fsaResultCheckBending_90.Text = "Bending / 90 degree / Lip";
            this.fsaResultCheckBending_90.UseVisualStyleBackColor = true;
            // 
            // fsaResultCheckBending_270
            // 
            this.fsaResultCheckBending_270.AutoSize = true;
            this.fsaResultCheckBending_270.Location = new System.Drawing.Point(6, 88);
            this.fsaResultCheckBending_270.Name = "fsaResultCheckBending_270";
            this.fsaResultCheckBending_270.Size = new System.Drawing.Size(164, 17);
            this.fsaResultCheckBending_270.TabIndex = 5;
            this.fsaResultCheckBending_270.Text = "Bending / 270 degree / Web";
            this.fsaResultCheckBending_270.UseVisualStyleBackColor = true;
            // 
            // sigantureCurves
            // 
            chartArea1.Name = "ChartArea1";
            this.sigantureCurves.ChartAreas.Add(chartArea1);
            legend1.Name = "Legend1";
            this.sigantureCurves.Legends.Add(legend1);
            this.sigantureCurves.Location = new System.Drawing.Point(407, 12);
            this.sigantureCurves.Name = "sigantureCurves";
            series1.ChartArea = "ChartArea1";
            series1.Legend = "Legend1";
            series1.Name = "Series1";
            this.sigantureCurves.Series.Add(series1);
            this.sigantureCurves.Size = new System.Drawing.Size(705, 572);
            this.sigantureCurves.TabIndex = 4;
            this.sigantureCurves.Text = "chart1";
            // 
            // Minimas
            // 
            this.Minimas.AutoSize = true;
            this.Minimas.Location = new System.Drawing.Point(12, 156);
            this.Minimas.Name = "Minimas";
            this.Minimas.Size = new System.Drawing.Size(83, 13);
            this.Minimas.TabIndex = 5;
            this.Minimas.Text = "Minimum Values";
            // 
            // fsaResultsMinimaText
            // 
            this.fsaResultsMinimaText.Location = new System.Drawing.Point(15, 172);
            this.fsaResultsMinimaText.Multiline = true;
            this.fsaResultsMinimaText.Name = "fsaResultsMinimaText";
            this.fsaResultsMinimaText.Size = new System.Drawing.Size(386, 412);
            this.fsaResultsMinimaText.TabIndex = 6;
            // 
            // FsaResultFormAllModes
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1124, 596);
            this.Controls.Add(this.fsaResultsMinimaText);
            this.Controls.Add(this.Minimas);
            this.Controls.Add(this.sigantureCurves);
            this.Controls.Add(this.groupBox1);
            this.Controls.Add(this.fsaResultUnit);
            this.Controls.Add(this.Unit);
            this.Name = "FsaResultFormAllModes";
            this.Text = "FsaResultFormAllModes";
            this.groupBox1.ResumeLayout(false);
            this.groupBox1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.sigantureCurves)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Label Unit;
        private System.Windows.Forms.ComboBox fsaResultUnit;
        private System.Windows.Forms.CheckBox fsaResultCheckAxial;
        private System.Windows.Forms.GroupBox groupBox1;
        private System.Windows.Forms.CheckBox fsaResultCheckBending_270;
        private System.Windows.Forms.CheckBox fsaResultCheckBending_90;
        private System.Windows.Forms.CheckBox fsaResultCheckBending_0;
        private System.Windows.Forms.DataVisualization.Charting.Chart sigantureCurves;
        private System.Windows.Forms.Label Minimas;
        private System.Windows.Forms.TextBox fsaResultsMinimaText;
    }
}