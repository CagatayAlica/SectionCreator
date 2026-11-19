using System.Globalization;

namespace Cufsm.Cli;

internal sealed record CommandLineOptions(
    string OutputDirectory,
    double WebMm,
    double FlangeMm,
    double LipMm,
    double ThicknessMm,
    double InsideRadiusMm,
    int RotationDegrees,
    double YieldStressMpa,
    double UltimateStressMpa,
    bool ShowHelp,
    bool ShowVersion)
{
    public const string HelpText = """
        Cufsm.Cli — standalone C# signature-curve analysis

        Usage:
          Cufsm.Cli [options]

        Options (defaults reproduce EurocodeFunctions_V05/Main.py):
          --output PATH       Output directory (artifacts/csharp)
          --web MM            Web height (140)
          --flange MM         Flange width (45)
          --lip MM            Lip length (10)
          --thickness MM      Nominal thickness (1.2)
          --radius MM         Inside corner radius (2.5)
          --rotation DEG      0, 90, 180, or 270 (270)
          --fy MPA            Yield stress (350)
          --fu MPA            Ultimate stress (420)
          --help              Show this help
          --version           Show version
        """;

    public static CommandLineOptions Parse(IReadOnlyList<string> args)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var showHelp = false;
        var showVersion = false;
        for (var index = 0; index < args.Count; index++)
        {
            var argument = args[index];
            if (argument is "--help" or "-h")
            {
                showHelp = true;
                continue;
            }

            if (argument is "--version" or "-V")
            {
                showVersion = true;
                continue;
            }

            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Unknown argument '{argument}'. Use --help for options.");
            }

            if (index + 1 >= args.Count)
            {
                throw new ArgumentException($"Missing value after '{argument}'.");
            }

            values[argument] = args[++index];
        }

        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "--output", "--web", "--flange", "--lip", "--thickness", "--radius", "--rotation", "--fy", "--fu",
        };
        var unknown = values.Keys.FirstOrDefault(key => !known.Contains(key));
        if (unknown is not null)
        {
            throw new ArgumentException($"Unknown option '{unknown}'. Use --help for options.");
        }

        return new CommandLineOptions(
            GetString(values, "--output", Path.Combine("artifacts", "csharp")),
            GetDouble(values, "--web", 120),
            GetDouble(values, "--flange", 60),
            GetDouble(values, "--lip", 15),
            GetDouble(values, "--thickness", 2.0),
            GetDouble(values, "--radius", 2.5),
            GetInt(values, "--rotation", 0),
            GetDouble(values, "--fy", 280),
            GetDouble(values, "--fu", 360),
            showHelp,
            showVersion);
    }

    private static string GetString(IReadOnlyDictionary<string, string> values, string key, string defaultValue) =>
        values.TryGetValue(key, out var value) ? value : defaultValue;

    private static double GetDouble(IReadOnlyDictionary<string, string> values, string key, double defaultValue)
    {
        if (!values.TryGetValue(key, out var raw))
        {
            return defaultValue;
        }

        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new ArgumentException($"'{raw}' is not a valid number for {key}.");
    }

    private static int GetInt(IReadOnlyDictionary<string, string> values, string key, int defaultValue)
    {
        if (!values.TryGetValue(key, out var raw))
        {
            return defaultValue;
        }

        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new ArgumentException($"'{raw}' is not a valid integer for {key}.");
    }
}
