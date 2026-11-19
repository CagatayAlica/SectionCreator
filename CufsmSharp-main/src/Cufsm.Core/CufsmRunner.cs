namespace Cufsm.Core;

public sealed class CufsmRunner
{
    public static readonly double[] MainLengthsIn =
    [
        0.5, 0.75, 1, 1.25, 1.5, 1.75, 2, 2.25, 2.5, 2.75, 3, 3.25, 3.5, 3.75, 4,
        4.25, 4.5, 4.75, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20,
        22, 24, 26, 28, 30, 32, 34, 36, 38, 40, 42, 44, 46, 48, 50, 52, 54, 56, 58,
        60, 66, 72, 78, 84, 90, 96, 102, 108, 114, 120, 132, 144, 156, 168, 180, 204,
        228, 252, 276, 300,
    ];

    private readonly FiniteStripSolver solver;

    public CufsmRunner(FiniteStripSolver? solver = null)
    {
        this.solver = solver ?? new FiniteStripSolver();
    }

    public CufsmRunResult Run(Material material, CSectionInput sectionInput)
    {
        var section = CSectionFactory.Create(sectionInput);
        var axial = RunCase(AnalysisCase.Axial, material, section);
        var bending = RunCase(AnalysisCase.Bending, material, section);
        return new CufsmRunResult(material, section, axial, bending);
    }

    public SignatureCurveResult RunCase(AnalysisCase analysisCase, Material material, CSectionModel section)
    {
        var (nodes, elements) = FiniteStripModelBuilder.Build(section, material, analysisCase);
        var (signature, modes) = solver.Solve(nodes, elements, MainLengthsIn);
        var extrema = CurveFeatures.Find(MainLengthsIn, signature);
        var labels = new[] { "local", "distortional" };
        var criticalModes = extrema.Minima.Take(2).Select((minimum, index) => new CriticalMode(
            labels[index],
            minimum.X,
            minimum.X * FiniteStripModelBuilder.MillimetresPerInch,
            minimum.Y,
            minimum.Y * material.YieldStressMpa)).ToArray();
        return new SignatureCurveResult(
            analysisCase,
            MainLengthsIn,
            signature,
            modes,
            nodes,
            extrema,
            criticalModes);
    }
}
