using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cufsm.Core;
using SectionCreator.Core.Geometry;
using SectionCreator.Core.Storage;

namespace SectionCreator.Core.Fsa
{
    public enum FsaLoadCase
    {
        AxialCompression0,
        Bending0,
        Bending90,
        Bending270
    }

    public sealed class FsaCurvePoint
    {
        public double HalfWavelengthMm { get; set; }
        public double LoadFactor { get; set; }
        public double CriticalStressMpa { get; set; }
    }

    public sealed class FsaMinimum
    {
        public double HalfWavelengthMm { get; set; }
        public double LoadFactor { get; set; }
        public double CriticalStressMpa { get; set; }
    }

    public sealed class FsaModeSummary
    {
        public double CriticalLengthMm { get; set; }
        public double MinimumLoadFactor { get; set; }
        public double CriticalLengthMm2 { get; set; }
        public double MinimumLoadFactor2 { get; set; }
    }

    public sealed class FsaAnalysisSummary
    {
        public FsaModeSummary AxialCompression0 { get; set; }
        public FsaModeSummary Bending0 { get; set; }
        public FsaModeSummary Bending90 { get; set; }
        public FsaModeSummary Bending270 { get; set; }

        public static FsaAnalysisSummary From(FsaAnalysisResult result)
        {
            if (result == null) return null;

            var summary = new FsaAnalysisSummary();
            foreach (FsaCaseResult item in result.Cases)
            {
                var minima = item.Minima.OrderBy(value => value.LoadFactor).Take(2).ToList();
                var mode = minima.Count == 0 ? null : new FsaModeSummary
                {
                    CriticalLengthMm = minima[0].HalfWavelengthMm,
                    MinimumLoadFactor = minima[0].LoadFactor,
                    CriticalLengthMm2 = (minima.Count > 1 ? minima[1] : minima[0]).HalfWavelengthMm,
                    MinimumLoadFactor2 = (minima.Count > 1 ? minima[1] : minima[0]).LoadFactor
                };

                switch (item.LoadCase)
                {
                    case FsaLoadCase.AxialCompression0: summary.AxialCompression0 = mode; break;
                    case FsaLoadCase.Bending0: summary.Bending0 = mode; break;
                    case FsaLoadCase.Bending90: summary.Bending90 = mode; break;
                    case FsaLoadCase.Bending270: summary.Bending270 = mode; break;
                }
            }
            return summary;
        }
    }

    public sealed class FsaProfileSegment
    {
        public double StartXMm { get; set; }
        public double StartYMm { get; set; }
        public double EndXMm { get; set; }
        public double EndYMm { get; set; }
    }

    public sealed class FsaCaseResult
    {
        public FsaLoadCase LoadCase { get; set; }
        public IList<FsaCurvePoint> Curve { get; set; } = new List<FsaCurvePoint>();
        public IList<FsaMinimum> Minima { get; set; } = new List<FsaMinimum>();
    }

    public sealed class FsaAnalysisResult
    {
        public string SectionName { get; set; }
        public double YieldStressMpa { get; set; }
        public double ElasticModulusMpa { get; set; }
        public double ProfileCenterXMm { get; set; }
        public double ProfileCenterYMm { get; set; }
        public IList<FsaProfileSegment> ProfileSegments { get; set; } = new List<FsaProfileSegment>();
        public IList<FsaCaseResult> Cases { get; set; } = new List<FsaCaseResult>();
    }

    public sealed class FsaAnalyzer
    {
        private const double MillimetresPerInch = 25.4;
        private const double MpaToKsi = 0.1450377377;
        private readonly FiniteStripSolver _solver;

        private static bool IsOnFsaSide(Node node, bool doubleSection)
        {
            return !doubleSection || node.X >= 0.0;
        }

        public FsaAnalyzer()
            : this(null)
        {
        }

        internal FsaAnalyzer(FiniteStripSolver solver)
        {
            _solver = solver ?? new FiniteStripSolver();
        }

        public FsaAnalysisResult Analyze(SectionRecord record)
        {
            return Analyze(record, null);
        }

        public FsaAnalysisResult Analyze(SectionRecord record, IProgress<string> progress)
        {
            return Analyze(record, progress, CancellationToken.None);
        }

        public FsaAnalysisResult Analyze(
            SectionRecord record,
            IProgress<string> progress,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (record == null || record.Section == null || record.Gross == null || record.Material == null)
                throw new InvalidOperationException("FSA for a calculated section and material is required.");
            if (record.Section.Nodes.Count < 2 || record.Section.Elements.Count == 0)
                throw new InvalidOperationException("Section must contain at least two nodes and one element.");

            progress?.Report("FSA: calculating the center of gravity...");
            cancellationToken.ThrowIfCancellationRequested();
            var fsaCentroid = CalculateFsaCentroid(record);

            progress?.Report("FSA: preparing filtered profile elements...");
            cancellationToken.ThrowIfCancellationRequested();
            var result = new FsaAnalysisResult
            {
                SectionName = record.Name,
                YieldStressMpa = record.Material.YieldStress,
                ElasticModulusMpa = record.Material.ElasticModulus,
                ProfileCenterXMm = fsaCentroid.Item1,
                ProfileCenterYMm = fsaCentroid.Item2,
                ProfileSegments = record.Section.Elements
                    .Where(element =>
                    {
                        var start = record.Section.GetNode(element.StartNodeId);
                        var end = record.Section.GetNode(element.EndNodeId);
                        return IsOnFsaSide(start, record.DoubleSection) &&
                               IsOnFsaSide(end, record.DoubleSection);
                    })
                    .Select(element =>
                {
                    var start = record.Section.GetNode(element.StartNodeId);
                    var end = record.Section.GetNode(element.EndNodeId);
                    return new FsaProfileSegment
                    {
                        StartXMm = start.X,
                        StartYMm = start.Y,
                        EndXMm = end.X,
                        EndYMm = end.Y
                    };
                }).ToList()
            };

            foreach (var loadCase in new[]
            {
                FsaLoadCase.AxialCompression0,
                FsaLoadCase.Bending0,
                FsaLoadCase.Bending90,
                FsaLoadCase.Bending270
            })
            {
                cancellationToken.ThrowIfCancellationRequested();
                result.Cases.Add(AnalyzeCase(record, loadCase, progress, cancellationToken));
            }

            return result;
        }

        private FsaCaseResult AnalyzeCase(
            SectionRecord record,
            FsaLoadCase loadCase,
            IProgress<string> progress,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report("FSA: preparing nodes and elements for " + loadCase + "...");
            var section = record.Section;
            var material = record.Material;
            var sourceNodes = section.Nodes
                .Where(node => IsOnFsaSide(node, record.DoubleSection))
                .ToArray();
            var nodeIndexes = sourceNodes
                .Select((node, index) => new { node.Id, Index = index })
                .ToDictionary(item => item.Id, item => item.Index);
            var nodes = sourceNodes
                .Select((node, index) => new FiniteStripNode(
                    index,
                    node.X / MillimetresPerInch,
                    node.Y / MillimetresPerInch,
                    0.0))
                .ToArray();

            var elements = section.Elements
                .Where(element =>
                {
                    var start = section.GetNode(element.StartNodeId);
                    var end = section.GetNode(element.EndNodeId);
                    return IsOnFsaSide(start, record.DoubleSection) &&
                           IsOnFsaSide(end, record.DoubleSection) &&
                           nodeIndexes.ContainsKey(element.StartNodeId) &&
                           nodeIndexes.ContainsKey(element.EndNodeId);
                })
                .Select((element, index) =>
            {
                int nodeI = nodeIndexes[element.StartNodeId];
                int nodeJ = nodeIndexes[element.EndNodeId];
                if (nodeI < 0 || nodeI >= nodes.Length || nodeJ < 0 || nodeJ >= nodes.Length)
                    throw new InvalidOperationException("One of the section elements contains an invalid node number.");
                return new StripElement(index, nodeI, nodeJ, element.Thickness / MillimetresPerInch);
            }).ToArray();

            if (nodes.Length < 2 || elements.Length == 0)
                throw new InvalidOperationException("No valid profile found for FSA on the right side of the double section's symmetry axis.");

            progress?.Report("FSA: preparing stress distribution for " + loadCase + "...");
            var fsaCentroid = CalculateFsaCentroid(record);
            var stressedNodes = ApplyStress(nodes, record, loadCase, fsaCentroid.Item1, fsaCentroid.Item2);
            progress?.Report("FSA: solving finite strip eigenvalue problem for " + loadCase + "...");
            cancellationToken.ThrowIfCancellationRequested();
            var solved = _solver.Solve(
                stressedNodes,
                elements,
                CufsmRunner.MainLengthsIn,
                material.ElasticModulus * MpaToKsi,
                material.PoissonRatio,
                cancellationToken);

            var curve = solved.Signature.Select((value, index) => new FsaCurvePoint
            {
                HalfWavelengthMm = CufsmRunner.MainLengthsIn[index] * MillimetresPerInch,
                LoadFactor = value,
                CriticalStressMpa = value * material.YieldStress
            }).ToList();

            progress?.Report("FSA: searching for minimum values for " + loadCase + "...");
            cancellationToken.ThrowIfCancellationRequested();
            var minima = FindMinima(curve);
            return new FsaCaseResult { LoadCase = loadCase, Curve = curve, Minima = minima };
        }

        private static FiniteStripNode[] ApplyStress(
            IReadOnlyList<FiniteStripNode> nodes,
            SectionRecord record,
            FsaLoadCase loadCase,
            double centroidX,
            double centroidY)
        {
            double fyKsi = record.Material.YieldStress * MpaToKsi;
            bool axial = loadCase == FsaLoadCase.AxialCompression0;
            double angle = axial ? 0.0 : GetAngle(loadCase) * Math.PI / 180.0;
            double normalX = -Math.Sin(angle);
            double normalY = Math.Cos(angle);
            double maxProjection = nodes.Max(node => Math.Abs(
                (node.XIn * MillimetresPerInch - centroidX) * normalX +
                (node.YIn * MillimetresPerInch - centroidY) * normalY));

            if (maxProjection <= 0.0)
                throw new InvalidOperationException("No valid section dimensions found for FSA stress distribution.");

            return nodes.Select(node =>
            {
                double stress = axial
                    ? fyKsi
                    : -fyKsi * (((node.XIn * MillimetresPerInch - centroidX) * normalX +
                                  (node.YIn * MillimetresPerInch - centroidY) * normalY) / maxProjection);

                return new FiniteStripNode(node.Id, node.XIn, node.YIn, stress);
            }).ToArray();
        }

        private static Tuple<double, double> CalculateFsaCentroid(SectionRecord record)
        {
            double area = 0.0;
            double firstMomentX = 0.0;
            double firstMomentY = 0.0;

            foreach (var element in record.Section.Elements)
            {
                var start = record.Section.GetNode(element.StartNodeId);
                var end = record.Section.GetNode(element.EndNodeId);
                if (!IsOnFsaSide(start, record.DoubleSection) || !IsOnFsaSide(end, record.DoubleSection))
                    continue;

                double length = Math.Sqrt(
                    (end.X - start.X) * (end.X - start.X) +
                    (end.Y - start.Y) * (end.Y - start.Y));
                double weightedLength = length * element.Thickness;
                area += weightedLength;
                firstMomentX += weightedLength * (start.X + end.X) / 2.0;
                firstMomentY += weightedLength * (start.Y + end.Y) / 2.0;
            }

            if (area <= 0.0)
                throw new InvalidOperationException("No valid centroid found for FSA.");

            return Tuple.Create(firstMomentX / area, firstMomentY / area);
        }

        private static double GetAngle(FsaLoadCase loadCase)
        {
            switch (loadCase)
            {
                case FsaLoadCase.Bending90: return 90.0;
                case FsaLoadCase.Bending270: return 270.0;
                default: return 0.0;
            }
        }

        private static IList<FsaMinimum> FindMinima(IList<FsaCurvePoint> curve)
        {
            var minima = new List<FsaMinimum>();
            for (int i = 1; i < curve.Count - 1; i++)
            {
                if (curve[i].LoadFactor <= curve[i - 1].LoadFactor &&
                    curve[i].LoadFactor <= curve[i + 1].LoadFactor)
                {
                    minima.Add(new FsaMinimum
                    {
                        HalfWavelengthMm = curve[i].HalfWavelengthMm,
                        LoadFactor = curve[i].LoadFactor,
                        CriticalStressMpa = curve[i].CriticalStressMpa
                    });
                }
            }
            return minima;
        }
    }
}
