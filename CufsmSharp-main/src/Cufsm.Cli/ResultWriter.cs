using System.Globalization;
using System.Text;
using System.Text.Json;
using Cufsm.Core;

namespace Cufsm.Cli;

internal static class ResultWriter
{
    public static void Write(CufsmRunResult result, string outputDirectory)
    {
        var document = BuildDocument(result);
        var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(
            Path.Combine(outputDirectory, "csharp_results.json"),
            JsonSerializer.Serialize(document, jsonOptions) + Environment.NewLine,
            Encoding.UTF8);

        WriteCase(result.Axial, result.Section, outputDirectory);
        WriteCase(result.Bending, result.Section, outputDirectory);
        WriteSummary(result, outputDirectory);
    }

    private static object BuildDocument(CufsmRunResult result) => new
    {
        schema_version = 1,
        engine = new
        {
            name = "CufsmSharp",
            runtime = Environment.Version.ToString(),
            runtime_dependencies = new[] { "MathNet.Numerics 5.0.0 (included in published output)" },
            external_solver_process = false,
        },
        input = new
        {
            units = "mm, MPa",
            material = new
            {
                name = result.Material.Name,
                fy_mpa = result.Material.YieldStressMpa,
                fu_mpa = result.Material.UltimateStressMpa,
                e_mpa = result.Material.ElasticModulusMpa,
                poisson = result.Material.PoissonRatio,
            },
            finite_strip = new
            {
                elastic_modulus_ksi = FiniteStripSolver.ElasticModulusKsi,
                poisson_ratio = FiniteStripSolver.PoissonRatio,
                shear_modulus_ksi = FiniteStripSolver.ElasticModulusKsi /
                    (2.0 * (1.0 + FiniteStripSolver.PoissonRatio)),
                boundary_condition = FiniteStripSolver.BoundaryCondition,
                longitudinal_terms_per_length = new[] { FiniteStripSolver.LongitudinalTerm },
                eigenvalue_count = FiniteStripSolver.EigenvaluesToKeep,
                half_wavelength_unit = "in",
            },
            section = new
            {
                type = "lipped C",
                web_mm = result.Section.Input.WebMm,
                flange_mm = result.Section.Input.FlangeMm,
                lip_mm = result.Section.Input.LipMm,
                thickness_mm = result.Section.Input.ThicknessMm,
                inside_radius_mm = result.Section.Input.InsideRadiusMm,
                rotation_deg = result.Section.Input.RotationDegrees,
            },
        },
        section_properties = ToSectionProperties(result.Section.Properties),
        section_nodes_mm = result.Section.NodesMm.Select(node => new[] { node.X, node.Y }),
        cases = new[] { ToCase(result.Axial), ToCase(result.Bending) },
    };

    private static object ToSectionProperties(SectionProperties properties) => new
    {
        area_mm2 = properties.AreaMm2,
        centroid_x_mm = properties.CentroidXmm,
        centroid_y_mm = properties.CentroidYmm,
        ix_mm4 = properties.IxMm4,
        iy_mm4 = properties.IyMm4,
        ixy_mm4 = properties.IxyMm4,
        wx_mm3 = properties.WxMm3,
        wy_mm3 = properties.WyMm3,
        torsion_j_mm4 = properties.TorsionJMm4,
        warping_cw_mm6 = properties.WarpingCwMm6,
        shear_center_x_mm = properties.ShearCenterXmm,
        shear_center_y_mm = properties.ShearCenterYmm,
        xo_mm = properties.XoMm,
    };

    private static object ToCase(SignatureCurveResult result) => new
    {
        @case = result.Case.ToString().ToUpperInvariant(),
        lengths_in = result.LengthsIn,
        lengths_mm = result.LengthsIn.Select(value => value * FiniteStripModelBuilder.MillimetresPerInch),
        signature = result.Signature,
        all_modes = result.AllModes,
        minima = result.Extrema.Minima.Select(point => new[] { point.X, point.Y }),
        maxima = result.Extrema.Maxima.Select(point => new[] { point.X, point.Y }),
        critical_modes = result.CriticalModes.Select(mode => new
        {
            mode = mode.Mode,
            half_wavelength_in = mode.HalfWavelengthIn,
            half_wavelength_mm = mode.HalfWavelengthMm,
            load_factor = mode.LoadFactor,
            critical_stress_mpa = mode.CriticalStressMpa,
        }),
        stressed_nodes = result.StressedNodes.Select(node => new
        {
            id = node.Id,
            x_in = node.XIn,
            y_in = node.YIn,
            stress_ksi = node.StressKsi,
        }),
    };

    private static void WriteCase(SignatureCurveResult result, CSectionModel section, string outputDirectory)
    {
        var slug = result.Case.ToString().ToLowerInvariant();
        var csv = new StringBuilder("half_wavelength_in,half_wavelength_mm,load_factor\n");
        for (var index = 0; index < result.LengthsIn.Count; index++)
        {
            csv.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{result.LengthsIn[index]:G17},{result.LengthsIn[index] * 25.4:G17},{result.Signature[index]:G17}"));
        }

        File.WriteAllText(Path.Combine(outputDirectory, $"csharp_{slug}.csv"), csv.ToString(), Encoding.UTF8);
        SvgPlotter.Write(result, section, Path.Combine(outputDirectory, $"csharp_{slug}.svg"));
    }

    private static void WriteSummary(CufsmRunResult result, string outputDirectory)
    {
        var text = new StringBuilder();
        text.AppendLine("CufsmSharp — EurocodeFunctions_V05 Main.py equivalent");
        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Area = {result.Section.Properties.AreaMm2:F6} mm2"));
        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Ix = {result.Section.Properties.IxMm4:F6} mm4"));
        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"Iy = {result.Section.Properties.IyMm4:F6} mm4"));
        foreach (var analysis in new[] { result.Axial, result.Bending })
        {
            foreach (var mode in analysis.CriticalModes)
            {
                text.AppendLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{analysis.Case.ToString().ToUpperInvariant()} {mode.Mode}: " +
                    $"L={mode.HalfWavelengthMm:F3} mm; factor={mode.LoadFactor:G17}; " +
                    $"stress={mode.CriticalStressMpa:F9} MPa"));
            }
        }

        File.WriteAllText(Path.Combine(outputDirectory, "summary.txt"), text.ToString(), Encoding.UTF8);
    }
}
