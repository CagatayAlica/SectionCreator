namespace Cufsm.Core;

public enum AnalysisCase
{
    Axial,
    Bending,
}

public readonly record struct Point2D(double X, double Y);

public sealed record Material(
    string Name,
    double YieldStressMpa,
    double UltimateStressMpa,
    double ElasticModulusMpa = 210_000.0,
    double PoissonRatio = 0.3)
{
    public double ShearModulusMpa => ElasticModulusMpa / (2.0 * (1.0 + PoissonRatio));
}

public sealed record CSectionInput(
    double WebMm,
    double FlangeMm,
    double LipMm,
    double ThicknessMm,
    double InsideRadiusMm,
    int RotationDegrees = 270);

public sealed record SectionProperties(
    double AreaMm2,
    double CentroidXmm,
    double CentroidYmm,
    double IxMm4,
    double IyMm4,
    double IxyMm4,
    double WxMm3,
    double WyMm3,
    double RadiusXmm,
    double RadiusYmm,
    double ShearCenterXmm,
    double ShearCenterYmm,
    double WarpingCwMm6,
    double TorsionJMm4,
    double XoMm);

public sealed record CSectionModel(
    CSectionInput Input,
    IReadOnlyList<Point2D> NodesMm,
    SectionProperties Properties);

public sealed record FiniteStripNode(
    int Id,
    double XIn,
    double YIn,
    double StressKsi);

public sealed record StripElement(
    int Id,
    int NodeI,
    int NodeJ,
    double ThicknessIn);

public sealed record CriticalMode(
    string Mode,
    double HalfWavelengthIn,
    double HalfWavelengthMm,
    double LoadFactor,
    double CriticalStressMpa);

public sealed record CurveExtrema(
    IReadOnlyList<Point2D> Minima,
    IReadOnlyList<Point2D> Maxima);

public sealed record SignatureCurveResult(
    AnalysisCase Case,
    IReadOnlyList<double> LengthsIn,
    IReadOnlyList<double> Signature,
    IReadOnlyList<IReadOnlyList<double>> AllModes,
    IReadOnlyList<FiniteStripNode> StressedNodes,
    CurveExtrema Extrema,
    IReadOnlyList<CriticalMode> CriticalModes);

public sealed record CufsmRunResult(
    Material Material,
    CSectionModel Section,
    SignatureCurveResult Axial,
    SignatureCurveResult Bending);
