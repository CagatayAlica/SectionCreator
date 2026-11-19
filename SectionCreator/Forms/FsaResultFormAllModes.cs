using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using SectionCreator.Core.Fsa;

namespace SectionCreator.Forms
{
    public partial class FsaResultFormAllModes : Form
    {
        private readonly FsaAnalysisResult _result;
        private readonly Dictionary<string, List<MinimumMarker>> _caseMarkers = new Dictionary<string, List<MinimumMarker>>();

        private sealed class MinimumMarker
        {
            public double Wavelength { get; set; }
            public double LoadFactor { get; set; }
            public Color Color { get; set; }
        }

        private bool Imperial => fsaResultUnit.SelectedIndex == 1;
        private double LengthFactor => Imperial ? 1.0 / 25.4 : 1.0;
        private double StressFactor => Imperial ? 0.1450377377 : 1.0;
        private string LengthUnit => Imperial ? "in" : "mm";
        private string StressUnit => Imperial ? "ksi" : "MPa";

        public FsaResultFormAllModes(FsaAnalysisResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            _result = result;
            InitializeComponent();

            Text = "FSA Signature Curves - " + result.SectionName;
            fsaResultUnit.DropDownStyle = ComboBoxStyle.DropDownList;
            fsaResultUnit.Items.AddRange(new object[] { "Metric", "Imperial" });
            fsaResultUnit.SelectedIndex = 0;
            fsaResultCheckAxial.Checked = true;
            fsaResultCheckBending_0.Checked = true;
            fsaResultCheckBending_90.Checked = true;
            fsaResultCheckBending_270.Checked = true;
            sigantureCurves.PostPaint += ChartPaint;
            fsaResultUnit.SelectedIndexChanged += (sender, args) => Populate();
            fsaResultCheckAxial.CheckedChanged += (sender, args) => UpdateCaseVisibility();
            fsaResultCheckBending_0.CheckedChanged += (sender, args) => UpdateCaseVisibility();
            fsaResultCheckBending_90.CheckedChanged += (sender, args) => UpdateCaseVisibility();
            fsaResultCheckBending_270.CheckedChanged += (sender, args) => UpdateCaseVisibility();
            Populate();
        }

        private void Populate()
        {
            sigantureCurves.Series.Clear();
            _caseMarkers.Clear();
            sigantureCurves.Titles.Clear();
            sigantureCurves.Titles.Add("FSA Signature Curves - " + _result.SectionName);

            ChartArea area = sigantureCurves.ChartAreas["ChartArea1"];
            area.AxisX.Title = "Half wavelength (" + LengthUnit + ")";
            area.AxisY.Title = "Load factor";
            area.AxisX.IsLogarithmic = false;
            area.AxisY.IsLogarithmic = false;
            area.AxisX.LabelStyle.Format = "G4";
            area.AxisY.LabelStyle.Format = "G4";
            area.AxisX.MajorGrid.LineColor = Color.Gainsboro;
            area.AxisY.MajorGrid.LineColor = Color.Gainsboro;
            area.AxisX.MinorGrid.Enabled = true;
            area.AxisX.MinorGrid.LineColor = Color.FromArgb(230, 230, 230);
            area.AxisX.MinorGrid.LineDashStyle = ChartDashStyle.Dot;
            area.AxisX.MinorTickMark.Enabled = true;

            Color[] colors = { Color.Navy, Color.Firebrick, Color.DarkGreen, Color.DarkOrange };
            var lines = new System.Collections.Generic.List<string>
            {
                "fy = " + (_result.YieldStressMpa * StressFactor).ToString("G8", CultureInfo.InvariantCulture) + " " + StressUnit +
                    ", E = " + (_result.ElasticModulusMpa * StressFactor).ToString("G8", CultureInfo.InvariantCulture) + " " + StressUnit,
                string.Empty,
                "Minimum values"
            };

            for (int i = 0; i < _result.Cases.Count; i++)
            {
                FsaCaseResult item = _result.Cases[i];
                var series = new Series(GetCaseName(item.LoadCase))
                {
                    ChartType = SeriesChartType.Line,
                    BorderWidth = 2,
                    Color = colors[i % colors.Length],
                    ChartArea = "ChartArea1",
                    Legend = "Legend1"
                };

                foreach (FsaCurvePoint point in item.Curve)
                {
                    if (IsFinitePositive(point.HalfWavelengthMm) && IsFinitePositive(point.LoadFactor))
                        series.Points.AddXY(point.HalfWavelengthMm * LengthFactor, point.LoadFactor);
                }

                sigantureCurves.Series.Add(series);
                _caseMarkers[GetCaseName(item.LoadCase)] = CreateMinimumMarkers(item, colors[i % colors.Length]);
                lines.Add(GetCaseName(item.LoadCase) + ":");
                if (item.Minima.Count == 0)
                {
                    lines.Add("  local minimum bulunamadı.");
                }
                else
                {
                    foreach (FsaMinimum minimum in item.Minima)
                    {
                        lines.Add("  L = " + (minimum.HalfWavelengthMm * LengthFactor).ToString("F3", CultureInfo.InvariantCulture) +
                            " " + LengthUnit + ", Factor = " + minimum.LoadFactor.ToString("F3", CultureInfo.InvariantCulture) +
                            ", σcr = " + (minimum.CriticalStressMpa * StressFactor).ToString("F3", CultureInfo.InvariantCulture) + " " + StressUnit);
                    }
                }
            }

            fsaResultsMinimaText.Text = string.Join(Environment.NewLine, lines);
            UpdateCaseVisibility();
        }

        private static bool IsFinitePositive(double value)
        {
            return value > 0.0 && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private List<MinimumMarker> CreateMinimumMarkers(FsaCaseResult item, Color color)
        {
            var markers = new List<MinimumMarker>();
            foreach (FsaMinimum minimum in item.Minima)
            {
                if (!IsFinitePositive(minimum.HalfWavelengthMm) || !IsFinitePositive(minimum.LoadFactor))
                    continue;

                markers.Add(new MinimumMarker
                {
                    Wavelength = minimum.HalfWavelengthMm * LengthFactor,
                    LoadFactor = minimum.LoadFactor,
                    Color = color
                });
            }
            return markers;
        }

        private void ChartPaint(object sender, ChartPaintEventArgs e)
        {
            ChartArea area = sigantureCurves.ChartAreas["ChartArea1"];
            Graphics graphics = e.ChartGraphics.Graphics;
            var occupiedLabels = new List<RectangleF>();
            using (var font = new Font(FontFamily.GenericSansSerif, 8.0f, FontStyle.Regular))
            using (var brush = new SolidBrush(Color.FromArgb(30, Color.White)))
            using (var textBrush = new SolidBrush(Color.Black))
            {
                foreach (var group in _caseMarkers)
                {
                    Series series = sigantureCurves.Series.FindByName(group.Key);
                    if (series == null || !series.Enabled)
                        continue;

                    foreach (MinimumMarker marker in group.Value)
                    {
                        float tipX = (float)area.AxisX.ValueToPixelPosition(marker.Wavelength);
                        float tipY = (float)area.AxisY.ValueToPixelPosition(marker.LoadFactor);
                        string text = "L=" + marker.Wavelength.ToString("G5", CultureInfo.InvariantCulture) +
                            " " + LengthUnit + "\nFactor=" + marker.LoadFactor.ToString("G5", CultureInfo.InvariantCulture);
                        SizeF textSize = graphics.MeasureString(text, font);
                        float left = tipX - (textSize.Width + 8.0f) / 2.0f;
                        float top = tipY - textSize.Height - 14.0f;
                        bool labelAbove = true;
                        RectangleF labelRect = new RectangleF(left, top, textSize.Width + 8.0f, textSize.Height + 4.0f);

                        while (HasLabelCollision(labelRect, occupiedLabels))
                        {
                            top -= labelRect.Height + 6.0f;
                            labelRect.Y = top;
                        }

                        if (labelRect.Top < 4.0f)
                        {
                            labelAbove = false;
                            top = tipY + 14.0f;
                            labelRect.Y = top;
                            while (HasLabelCollision(labelRect, occupiedLabels))
                            {
                                top += labelRect.Height + 6.0f;
                                labelRect.Y = top;
                            }
                        }

                        occupiedLabels.Add(labelRect);
                        PointF connectorStart = labelAbove
                            ? new PointF(tipX, labelRect.Bottom)
                            : new PointF(tipX, labelRect.Top);
                        PointF connectorEnd = new PointF(tipX, tipY);

                        using (var markerPen = new Pen(marker.Color, 0.9f))
                        using (var markerBrush = new SolidBrush(marker.Color))
                        {
                            graphics.FillEllipse(markerBrush, tipX - 4.0f, tipY - 4.0f, 8.0f, 8.0f);
                            graphics.FillRectangle(brush, labelRect);
                            graphics.DrawRectangle(Pens.LightGray, labelRect.X, labelRect.Y, labelRect.Width, labelRect.Height);
                            graphics.DrawLine(markerPen, connectorStart, connectorEnd);
                        }
                        graphics.DrawString(text, font, textBrush, labelRect.X + 4.0f, labelRect.Y + 2.0f);
                    }
                }
            }
        }

        private static bool HasLabelCollision(RectangleF candidate, List<RectangleF> occupiedLabels)
        {
            foreach (RectangleF occupiedLabel in occupiedLabels)
            {
                if (candidate.IntersectsWith(occupiedLabel))
                    return true;
            }
            return false;
        }

        private void UpdateCaseVisibility()
        {
            SetCaseVisibility(FsaLoadCase.AxialCompression0, fsaResultCheckAxial.Checked);
            SetCaseVisibility(FsaLoadCase.Bending0, fsaResultCheckBending_0.Checked);
            SetCaseVisibility(FsaLoadCase.Bending90, fsaResultCheckBending_90.Checked);
            SetCaseVisibility(FsaLoadCase.Bending270, fsaResultCheckBending_270.Checked);
            UpdateAxesForVisibleSeries();
        }

        private void UpdateAxesForVisibleSeries()
        {
            ChartArea area = sigantureCurves.ChartAreas["ChartArea1"];
            area.AxisX.IsLogarithmic = false;
            area.AxisY.IsLogarithmic = false;
            area.AxisX.Minimum = double.NaN;
            area.AxisX.Maximum = double.NaN;
            area.AxisY.Minimum = double.NaN;
            area.AxisY.Maximum = double.NaN;

            double maxX = 0.0;
            double maxY = 0.0;
            double minX = double.MaxValue;
            int xPointCount = 0;
            bool allSeriesHavePoints = true;

            foreach (Series series in sigantureCurves.Series)
            {
                if (series.Points.Count == 0)
                    allSeriesHavePoints = false;

                if (!series.Enabled)
                    continue;

                foreach (DataPoint point in series.Points)
                {
                    if (!IsFinitePositive(point.XValue) || point.YValues.Length == 0 ||
                        !IsFinitePositive(point.YValues[0]))
                        continue;

                    minX = Math.Min(minX, point.XValue);
                    maxX = Math.Max(maxX, point.XValue);
                    maxY = Math.Max(maxY, point.YValues[0]);
                    xPointCount++;
                }
            }

            if (xPointCount == 0)
                return;

            area.AxisX.Maximum = maxX;
            area.AxisY.Maximum = maxY;

            // Logaritmik eksen yalnızca Chart kontrolünün geçerli bir aralık
            // oluşturabileceği durumda etkinleştirilir.
            area.AxisX.IsLogarithmic = allSeriesHavePoints && xPointCount > 1 && minX < maxX;
        }

        private void SetCaseVisibility(FsaLoadCase loadCase, bool visible)
        {
            string name = GetCaseName(loadCase);
            Series series = sigantureCurves.Series.FindByName(name);
            if (series != null)
                series.Enabled = visible;
        }

        private static string GetCaseName(FsaLoadCase loadCase)
        {
            switch (loadCase)
            {
                case FsaLoadCase.AxialCompression0: return "Axial compression 0°";
                case FsaLoadCase.Bending0: return "Bending 0°";
                case FsaLoadCase.Bending90: return "Bending 90°";
                case FsaLoadCase.Bending270: return "Bending 270°";
                default: return loadCase.ToString();
            }
        }
    }
}
