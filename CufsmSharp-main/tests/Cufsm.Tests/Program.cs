using System.Globalization;
using System.Text.Json;
using Cufsm.Core;

namespace Cufsm.Tests;

internal static class Program
{
    private const double CurveRelativeTolerance = 1e-4;
    private const double CurveAbsoluteTolerance = 1e-9;

    public static int Main(string[] args)
    {
        try
        {
            var referencePath = args.Length > 0
                ? args[0]
                : Path.Combine("artifacts", "reference", "python_reference.json");
            using var document = JsonDocument.Parse(File.ReadAllText(referencePath));
            var reference = document.RootElement;
            var result = new CufsmRunner().Run(
                new Material("S350", 280, 360),
                new CSectionInput(120, 60, 15, 2.0, 2.5, 0));

            VerifyFiniteStripDefinition(reference);
            VerifySection(reference, result.Section);
            var referenceCases = reference.GetProperty("cases").EnumerateArray()
                .ToDictionary(item => item.GetProperty("case").GetString()!, StringComparer.Ordinal);
            var axialError = VerifyCase(referenceCases["AXIAL"], result.Axial);
            var bendingError = VerifyCase(referenceCases["BENDING"], result.Bending);

            double? matlabAxialError = null;
            double? matlabBendingError = null;
            if (args.Length > 1)
            {
                using var matlabDocument = JsonDocument.Parse(File.ReadAllText(args[1]));
                var matlabReference = matlabDocument.RootElement;
                VerifyMatlabProvenance(matlabReference);
                VerifyFiniteStripDefinition(matlabReference);
                var matlabCases = matlabReference.GetProperty("cases").EnumerateArray()
                    .ToDictionary(item => item.GetProperty("case").GetString()!, StringComparer.Ordinal);
                matlabAxialError = VerifyCurveAndModes(matlabCases["AXIAL"], result.Axial);
                matlabBendingError = VerifyCurveAndModes(matlabCases["BENDING"], result.Bending);
            }

            Console.WriteLine("PASS — C# finite-strip regression suite");
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"AXIAL max relative signature error: {axialError:E6}"));
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"BENDING max relative signature error: {bendingError:E6}"));
            if (matlabAxialError.HasValue && matlabBendingError.HasValue)
            {
                Console.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"MATLAB AXIAL max relative signature error: {matlabAxialError.Value:E6}"));
                Console.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"MATLAB BENDING max relative signature error: {matlabBendingError.Value:E6}"));
            }
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"FAIL — {exception.Message}");
            return 1;
        }
    }

    private static void VerifyMatlabProvenance(JsonElement reference)
    {
        var provenance = reference.GetProperty("provenance");
        if (!string.Equals(
                provenance.GetProperty("source_release").GetString(),
                "v5.66",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("MATLAB reference is not from CUFSM v5.66.");
        }

        if (!string.Equals(
                provenance.GetProperty("solver").GetString(),
                "stripmain.m",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("MATLAB reference was not produced by stripmain.m.");
        }

        if (provenance.GetProperty("core_analysis_changed_since_release").GetBoolean())
        {
            throw new InvalidOperationException("CUFSM analysis/ changed after the compiled MATLAB release.");
        }

        if (!string.Equals(
                provenance.GetProperty("release_analysis_tree").GetString(),
                provenance.GetProperty("current_analysis_tree").GetString(),
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Compiled and current CUFSM analysis/ trees differ.");
        }
    }

    private static void VerifyFiniteStripDefinition(JsonElement reference)
    {
        var definition = reference.GetProperty("input").GetProperty("finite_strip");
        AssertClose(
            "finite_strip.elastic_modulus_ksi",
            definition.GetProperty("elastic_modulus_ksi").GetDouble(),
            FiniteStripSolver.ElasticModulusKsi,
            0,
            0);
        AssertClose(
            "finite_strip.poisson_ratio",
            definition.GetProperty("poisson_ratio").GetDouble(),
            FiniteStripSolver.PoissonRatio,
            0,
            0);
        if (definition.GetProperty("eigenvalue_count").GetInt32() != FiniteStripSolver.EigenvaluesToKeep)
        {
            throw new InvalidOperationException("Finite-strip eigenvalue count differs.");
        }

        if (!string.Equals(
                definition.GetProperty("boundary_condition").GetString(),
                FiniteStripSolver.BoundaryCondition,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Finite-strip boundary condition differs.");
        }

        var longitudinalTerms = definition.GetProperty("longitudinal_terms_per_length")
            .EnumerateArray().Select(item => item.GetInt32()).ToArray();
        if (longitudinalTerms.Length != 1 || longitudinalTerms[0] != FiniteStripSolver.LongitudinalTerm)
        {
            throw new InvalidOperationException("Finite-strip longitudinal term differs.");
        }
    }

    private static void VerifySection(JsonElement reference, CSectionModel section)
    {
        var properties = reference.GetProperty("section_properties");
        var actual = section.Properties;
        AssertClose("area_mm2", properties.GetProperty("area_mm2").GetDouble(), actual.AreaMm2, 1e-10, 1e-8);
        AssertClose("centroid_x_mm", properties.GetProperty("centroid_x_mm").GetDouble(), actual.CentroidXmm, 1e-10, 1e-8);
        AssertClose("centroid_y_mm", properties.GetProperty("centroid_y_mm").GetDouble(), actual.CentroidYmm, 1e-10, 1e-8);
        AssertClose("ix_mm4", properties.GetProperty("ix_mm4").GetDouble(), actual.IxMm4, 1e-10, 1e-8);
        AssertClose("iy_mm4", properties.GetProperty("iy_mm4").GetDouble(), actual.IyMm4, 1e-10, 1e-8);
        AssertClose("ixy_mm4", properties.GetProperty("ixy_mm4").GetDouble(), actual.IxyMm4, 1e-10, 1e-8);
        AssertClose("wx_mm3", properties.GetProperty("wx_mm3").GetDouble(), actual.WxMm3, 1e-10, 1e-8);
        AssertClose("wy_mm3", properties.GetProperty("wy_mm3").GetDouble(), actual.WyMm3, 1e-10, 1e-8);
        AssertClose("torsion_j_mm4", properties.GetProperty("torsion_j_mm4").GetDouble(), actual.TorsionJMm4, 1e-10, 1e-8);
        AssertClose("warping_cw_mm6", properties.GetProperty("warping_cw_mm6").GetDouble(), actual.WarpingCwMm6, 1e-10, 1e-8);
        AssertClose("shear_center_x_mm", properties.GetProperty("shear_center_x_mm").GetDouble(), actual.ShearCenterXmm, 1e-10, 1e-8);
        AssertClose("shear_center_y_mm", properties.GetProperty("shear_center_y_mm").GetDouble(), actual.ShearCenterYmm, 1e-10, 1e-8);
        AssertClose("xo_mm", properties.GetProperty("xo_mm").GetDouble(), actual.XoMm, 1e-10, 1e-8);

        var nodes = reference.GetProperty("section_nodes_mm").EnumerateArray().ToArray();
        if (nodes.Length != section.NodesMm.Count)
        {
            throw new InvalidOperationException($"Section node count differs: {nodes.Length} vs {section.NodesMm.Count}.");
        }

        for (var index = 0; index < nodes.Length; index++)
        {
            var coordinates = nodes[index].EnumerateArray().Select(item => item.GetDouble()).ToArray();
            AssertClose($"node[{index}].x", coordinates[0], section.NodesMm[index].X, 0, 1e-11);
            AssertClose($"node[{index}].y", coordinates[1], section.NodesMm[index].Y, 0, 1e-11);
        }
    }

    private static double VerifyCase(JsonElement reference, SignatureCurveResult actual)
    {
        var maximumRelativeError = VerifyCurveAndModes(reference, actual);

        var expectedNodes = reference.GetProperty("stressed_nodes").EnumerateArray().ToArray();
        if (expectedNodes.Length != actual.StressedNodes.Count)
        {
            throw new InvalidOperationException($"{actual.Case}: stressed-node count differs.");
        }

        for (var index = 0; index < expectedNodes.Length; index++)
        {
            var values = expectedNodes[index].EnumerateArray().Select(item => item.GetDouble()).ToArray();
            AssertClose($"{actual.Case} stress[{index}]", values[7], actual.StressedNodes[index].StressKsi, 1e-10, 1e-10);
        }

        var expectedCritical = reference.GetProperty("critical_modes").EnumerateArray().ToArray();
        if (expectedCritical.Length != actual.CriticalModes.Count)
        {
            throw new InvalidOperationException($"{actual.Case}: critical-mode count differs.");
        }

        for (var index = 0; index < expectedCritical.Length; index++)
        {
            var expectedMode = expectedCritical[index];
            var actualMode = actual.CriticalModes[index];
            if (!string.Equals(expectedMode.GetProperty("mode").GetString(), actualMode.Mode, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"{actual.Case}: critical-mode name differs at {index}.");
            }

            AssertClose(
                $"{actual.Case} critical length[{index}]",
                expectedMode.GetProperty("half_wavelength_in").GetDouble(),
                actualMode.HalfWavelengthIn,
                0,
                1e-12);
            AssertClose(
                $"{actual.Case} critical factor[{index}]",
                expectedMode.GetProperty("load_factor").GetDouble(),
                actualMode.LoadFactor,
                CurveRelativeTolerance,
                CurveAbsoluteTolerance);
        }

        return maximumRelativeError;
    }

    private static double VerifyCurveAndModes(JsonElement reference, SignatureCurveResult actual)
    {
        var expectedLengths = reference.GetProperty("lengths_in").EnumerateArray().Select(item => item.GetDouble()).ToArray();
        var expectedSignature = reference.GetProperty("signature").EnumerateArray().Select(item => item.GetDouble()).ToArray();
        if (expectedLengths.Length != actual.LengthsIn.Count || expectedSignature.Length != actual.Signature.Count)
        {
            throw new InvalidOperationException($"{actual.Case}: curve length differs.");
        }

        var maximumRelativeError = 0.0;
        for (var index = 0; index < expectedLengths.Length; index++)
        {
            AssertClose($"{actual.Case} length[{index}]", expectedLengths[index], actual.LengthsIn[index], 0, 0);
            AssertClose(
                $"{actual.Case} signature[{index}]",
                expectedSignature[index],
                actual.Signature[index],
                CurveRelativeTolerance,
                CurveAbsoluteTolerance);
            maximumRelativeError = Math.Max(
                maximumRelativeError,
                Math.Abs(actual.Signature[index] - expectedSignature[index]) / Math.Max(Math.Abs(expectedSignature[index]), 1e-14));
        }

        var expectedModes = reference.GetProperty("all_modes").EnumerateArray().ToArray();
        if (expectedModes.Length != actual.AllModes.Count)
        {
            throw new InvalidOperationException($"{actual.Case}: mode-row count differs.");
        }

        for (var row = 0; row < expectedModes.Length; row++)
        {
            var expectedRow = expectedModes[row].EnumerateArray().Select(item => item.GetDouble()).ToArray();
            if (expectedRow.Length != actual.AllModes[row].Count)
            {
                throw new InvalidOperationException($"{actual.Case}: mode count differs at row {row}.");
            }

            for (var column = 0; column < expectedRow.Length; column++)
            {
                AssertClose(
                    $"{actual.Case} mode[{row},{column}]",
                    expectedRow[column],
                    actual.AllModes[row][column],
                    CurveRelativeTolerance,
                    CurveAbsoluteTolerance);
            }
        }

        return maximumRelativeError;
    }

    private static void AssertClose(
        string label,
        double expected,
        double actual,
        double relativeTolerance,
        double absoluteTolerance)
    {
        var tolerance = Math.Max(absoluteTolerance, relativeTolerance * Math.Abs(expected));
        if (Math.Abs(actual - expected) > tolerance)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"{label}: expected {expected:G17}, actual {actual:G17}, tolerance {tolerance:G6}."));
        }
    }
}
