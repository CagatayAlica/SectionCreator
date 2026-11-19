using System.Globalization;
using System.Net;
using System.Text;
using Cufsm.Core;

namespace Cufsm.Cli;

internal static class SvgPlotter
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static void Write(SignatureCurveResult result, CSectionModel section, string path)
    {
        const double width = 1400;
        const double height = 760;
        var plot = new Rect(80, 125, 850, 540);
        var sectionPlot = new Rect(995, 125, 330, 540);
        var minX = Math.Log10(result.LengthsIn.Min());
        var maxX = Math.Log10(result.LengthsIn.Max());
        var maxY = result.Signature.Max() * 1.08;
        var builder = new StringBuilder();
        builder.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        builder.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height}\" role=\"img\">");
        builder.AppendLine("<style>text{font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif;fill:#263238}.grid{stroke:#cfd8dc;stroke-width:1}.axis{stroke:#37474f;stroke-width:1.5}.curve{fill:none;stroke:#1565c0;stroke-width:3}.section{fill:none;stroke:#263238;stroke-width:3}.marker{fill:#c62828}</style>");
        builder.AppendLine("<rect width=\"1400\" height=\"760\" fill=\"white\"/>");
        builder.AppendLine($"<text x=\"700\" y=\"42\" text-anchor=\"middle\" font-size=\"25\" font-weight=\"600\">C# standalone — {Escape(result.Case.ToString().ToUpperInvariant())} signature curve</text>");
        builder.AppendLine($"<text x=\"700\" y=\"74\" text-anchor=\"middle\" font-size=\"16\">C {F(section.Input.WebMm)} × {F(section.Input.FlangeMm)} × {F(section.Input.LipMm)} — t {F(section.Input.ThicknessMm)} mm</text>");

        DrawCurveAxes(builder, plot, minX, maxX, maxY, result.Case);
        var curvePoints = result.LengthsIn.Zip(result.Signature, (x, y) =>
            $"{F(Map(Math.Log10(x), minX, maxX, plot.Left, plot.Right))},{F(Map(y, 0, maxY, plot.Bottom, plot.Top))}");
        builder.AppendLine($"<polyline class=\"curve\" points=\"{string.Join(' ', curvePoints)}\"/>");

        for (var index = 0; index < Math.Min(2, result.Extrema.Minima.Count); index++)
        {
            var minimum = result.Extrema.Minima[index];
            var x = Map(Math.Log10(minimum.X), minX, maxX, plot.Left, plot.Right);
            var y = Map(minimum.Y, 0, maxY, plot.Bottom, plot.Top);
            builder.AppendLine($"<circle class=\"marker\" cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"6\"/>");
            var labelY = index == 0 ? y + 28 : y - 14;
            builder.AppendLine($"<text x=\"{F(x + 9)}\" y=\"{F(labelY)}\" font-size=\"14\">Mode {index + 1}: {F(minimum.X * 25.4, 2)} mm, {F(minimum.Y, 6)}</text>");
        }

        DrawSection(builder, sectionPlot, section.NodesMm);
        builder.AppendLine("</svg>");
        File.WriteAllText(path, builder.ToString(), Encoding.UTF8);
    }

    private static void DrawCurveAxes(StringBuilder builder, Rect plot, double minX, double maxX, double maxY, AnalysisCase analysisCase)
    {
        for (var index = 0; index <= 5; index++)
        {
            var yValue = maxY * index / 5.0;
            var y = Map(yValue, 0, maxY, plot.Bottom, plot.Top);
            builder.AppendLine($"<line class=\"grid\" x1=\"{F(plot.Left)}\" y1=\"{F(y)}\" x2=\"{F(plot.Right)}\" y2=\"{F(y)}\"/>");
            builder.AppendLine($"<text x=\"{F(plot.Left - 12)}\" y=\"{F(y + 5)}\" text-anchor=\"end\" font-size=\"13\">{F(yValue, 3)}</text>");
        }

        foreach (var tick in new[] { 0.5, 1.0, 10.0, 100.0, 300.0 })
        {
            var x = Map(Math.Log10(tick), minX, maxX, plot.Left, plot.Right);
            builder.AppendLine($"<line class=\"grid\" x1=\"{F(x)}\" y1=\"{F(plot.Top)}\" x2=\"{F(x)}\" y2=\"{F(plot.Bottom)}\"/>");
            builder.AppendLine($"<text x=\"{F(x)}\" y=\"{F(plot.Bottom + 25)}\" text-anchor=\"middle\" font-size=\"13\">{F(tick)}</text>");
        }

        builder.AppendLine($"<rect x=\"{F(plot.Left)}\" y=\"{F(plot.Top)}\" width=\"{F(plot.Width)}\" height=\"{F(plot.Height)}\" fill=\"none\" class=\"axis\"/>");
        builder.AppendLine($"<text x=\"{F((plot.Left + plot.Right) / 2)}\" y=\"{F(plot.Bottom + 60)}\" text-anchor=\"middle\" font-size=\"17\">Half-wavelength [in]</text>");
        var yLabel = analysisCase == AnalysisCase.Axial ? "Load factor — Pcr / Py" : "Load factor — Mcr / My";
        builder.AppendLine($"<text x=\"24\" y=\"{F((plot.Top + plot.Bottom) / 2)}\" transform=\"rotate(-90 24 {F((plot.Top + plot.Bottom) / 2)})\" text-anchor=\"middle\" font-size=\"17\">{Escape(yLabel)}</text>");
        builder.AppendLine($"<text x=\"{F((plot.Left + plot.Right) / 2)}\" y=\"106\" text-anchor=\"middle\" font-size=\"19\" font-weight=\"600\">SIGNATURE CURVE</text>");
    }

    private static void DrawSection(StringBuilder builder, Rect plot, IReadOnlyList<Point2D> nodes)
    {
        var minX = nodes.Min(node => node.X);
        var maxX = nodes.Max(node => node.X);
        var minY = nodes.Min(node => node.Y);
        var maxY = nodes.Max(node => node.Y);
        const double padding = 22;
        var scale = Math.Min(
            (plot.Width - 2 * padding) / Math.Max(maxX - minX, 1e-12),
            (plot.Height - 2 * padding) / Math.Max(maxY - minY, 1e-12));
        var contentWidth = (maxX - minX) * scale;
        var contentHeight = (maxY - minY) * scale;
        var xOffset = plot.Left + (plot.Width - contentWidth) / 2.0;
        var yOffset = plot.Top + (plot.Height - contentHeight) / 2.0;
        var points = nodes.Select(node =>
            $"{F(xOffset + (node.X - minX) * scale)},{F(yOffset + (maxY - node.Y) * scale)}");

        builder.AppendLine($"<rect x=\"{F(plot.Left)}\" y=\"{F(plot.Top)}\" width=\"{F(plot.Width)}\" height=\"{F(plot.Height)}\" fill=\"#fafafa\" stroke=\"#cfd8dc\"/>");
        builder.AppendLine($"<polyline class=\"section\" points=\"{string.Join(' ', points)}\"/>");
        builder.AppendLine($"<text x=\"{F((plot.Left + plot.Right) / 2)}\" y=\"106\" text-anchor=\"middle\" font-size=\"19\" font-weight=\"600\">SECTION</text>");
        builder.AppendLine($"<text x=\"{F((plot.Left + plot.Right) / 2)}\" y=\"{F(plot.Bottom + 32)}\" text-anchor=\"middle\" font-size=\"15\">centreline geometry [mm]</text>");
    }

    private static double Map(double value, double sourceMin, double sourceMax, double targetMin, double targetMax) =>
        targetMin + (value - sourceMin) / (sourceMax - sourceMin) * (targetMax - targetMin);

    private static string F(double value, int digits = 3) => value.ToString($"F{digits}", Invariant);

    private static string Escape(string value) => WebUtility.HtmlEncode(value);

    private readonly record struct Rect(double Left, double Top, double Width, double Height)
    {
        public double Right => Left + Width;
        public double Bottom => Top + Height;
    }
}
