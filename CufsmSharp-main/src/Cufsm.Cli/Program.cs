using System.Globalization;
using Cufsm.Core;

namespace Cufsm.Cli;

internal static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            var options = CommandLineOptions.Parse(args);
            if (options.ShowHelp)
            {
                Console.WriteLine(CommandLineOptions.HelpText);
                return 0;
            }

            if (options.ShowVersion)
            {
                var version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "unknown";
                Console.WriteLine($"CufsmSharp {version}");
                return 0;
            }

            Directory.CreateDirectory(options.OutputDirectory);
            var material = new Material("S280", options.YieldStressMpa, options.UltimateStressMpa);
            var sectionInput = new CSectionInput(
                options.WebMm,
                options.FlangeMm,
                options.LipMm,
                options.ThicknessMm,
                options.InsideRadiusMm,
                options.RotationDegrees);
            var result = new CufsmRunner().Run(material, sectionInput);
            ResultWriter.Write(result, options.OutputDirectory);

            Console.WriteLine($"C# CUFSM results: {Path.GetFullPath(options.OutputDirectory)}");
            PrintCriticalModes(result.Axial);
            PrintCriticalModes(result.Bending);
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Error: {exception.Message}");
            return 1;
        }
    }

    private static void PrintCriticalModes(SignatureCurveResult result)
    {
        foreach (var mode in result.CriticalModes)
        {
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{result.Case.ToString().ToUpperInvariant()} {mode.Mode}: " +
                $"L={mode.HalfWavelengthMm:F3} mm, factor={mode.LoadFactor:G12}, " +
                $"stress={mode.CriticalStressMpa:F6} MPa"));
        }
    }
}
