namespace Cufsm.Core;

public static class FiniteStripModelBuilder
{
    public const double MillimetresPerInch = 25.4;
    public const double MpaToKsi = 0.1450377377;

    public static (IReadOnlyList<FiniteStripNode> Nodes, IReadOnlyList<StripElement> Elements) Build(
        CSectionModel section,
        Material material,
        AnalysisCase analysisCase)
    {
        var nodes = section.NodesMm
            .Select((point, index) => new FiniteStripNode(
                index,
                point.X / MillimetresPerInch,
                point.Y / MillimetresPerInch,
                0.0))
            .ToArray();

        var thicknessIn = section.Input.ThicknessMm / MillimetresPerInch;
        var elements = Enumerable.Range(0, nodes.Length - 1)
            .Select(index => new StripElement(index, index, index + 1, thicknessIn))
            .ToArray();

        var stressedNodes = ApplyStress(nodes, section, material, analysisCase);
        return (stressedNodes, elements);
    }

    private static FiniteStripNode[] ApplyStress(
        IReadOnlyList<FiniteStripNode> nodes,
        CSectionModel section,
        Material material,
        AnalysisCase analysisCase)
    {
        var properties = section.Properties;
        var fyKsi = material.YieldStressMpa * MpaToKsi;
        if (analysisCase == AnalysisCase.Axial)
        {
            return nodes.Select(node => node with { StressKsi = fyKsi }).ToArray();
        }

        var toIn = 1.0 / MillimetresPerInch;
        var area = properties.AreaMm2 * Math.Pow(toIn, 2);
        var centroidX = properties.CentroidXmm * toIn;
        var centroidY = properties.CentroidYmm * toIn;
        var ix = properties.IxMm4 * Math.Pow(toIn, 4);
        var iy = properties.IyMm4 * Math.Pow(toIn, 4);
        const double ixy = 0.0; // BucklingAnalysis.py explicitly supplies zero here.
        var wx = properties.WxMm3 * Math.Pow(toIn, 3);
        var mxx = wx * fyKsi;
        var thicknessIn = section.Input.ThicknessMm * toIn;
        var offsetX = -thicknessIn / 2.0;
        var offsetY = -thicknessIn / 2.0;

        _ = area; // Kept visible because it is part of the original section-property basis.
        var denominator = iy * ix - ixy * ixy;
        return nodes.Select(node =>
        {
            var stress = -(
                (mxx * ixy) * (node.XIn - centroidX - offsetX) -
                (mxx * iy) * (node.YIn - centroidY - offsetY)) / denominator;
            return node with { StressKsi = stress };
        }).ToArray();
    }
}
