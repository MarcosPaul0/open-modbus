using System.Globalization;
using System.Xml;

namespace OpenModbus.QualityGates;

/// <summary>Joins the Cobertura reports of the test runs and compares each layer, and their total, with the limits.</summary>
public static class CoverageGate
{
    public const decimal MinimumLines = 90;
    public const decimal MinimumBranches = 85;

    public static IReadOnlyList<string> Layers { get; } =
        ["OpenModbus.Domain", "OpenModbus.Application", "OpenModbus.Infrastructure", "OpenModbus.Desktop"];

    /// <param name="folders">One folder for each test run, so that a run without a result is noticed.</param>
    /// <returns>The exit code: 0 when every limit is met.</returns>
    public static int Run(IReadOnlyList<string> folders, TextWriter output)
    {
        if (folders.Count == 0)
        {
            output.WriteLine("Give the folder with the results of each test run.");
            return 1;
        }

        var coverage = new CoverageReport();
        var failures = new List<string>();
        foreach (var folder in folders)
        {
            if (!TryAdd(coverage, folder, out var failure))
            {
                failures.Add(failure);
            }
        }

        foreach (var layer in Layers)
        {
            Compare(layer, coverage.Of(layer), failures, output);
        }

        Compare("Total", coverage.Total, failures, output);
        failures.ForEach(failure => output.WriteLine($"FAILED {failure}"));
        return failures.Count == 0 ? 0 : 1;
    }

    private static bool TryAdd(CoverageReport coverage, string folder, out string failure)
    {
        failure = $"{folder}: no coverage result of a layer";
        if (!Directory.Exists(folder))
        {
            return false;
        }

        var hasLayer = false;
        foreach (var file in Directory.EnumerateFiles(folder, "*.cobertura.xml", SearchOption.AllDirectories))
        {
            try
            {
                hasLayer |= coverage.Add(file, Layers);
            }
            catch (XmlException)
            {
                failure = $"{file}: not a readable coverage result";
                return false;
            }
        }

        return hasLayer;
    }

    private static void Compare(string name, Coverage coverage, List<string> failures, TextWriter output)
    {
        if (coverage.Lines.Count == 0)
        {
            failures.Add($"{name}: absent from the coverage results");
            return;
        }

        output.WriteLine($"{name}: lines {Text(coverage.Lines)}, branches {Text(coverage.Branches)}");
        Check(name, "lines", coverage.Lines, MinimumLines, failures);
        Check(name, "branches", coverage.Branches, MinimumBranches, failures);
    }

    private static void Check(string name, string kind, Ratio ratio, decimal minimum, List<string> failures)
    {
        if (ratio.Percent < minimum)
        {
            failures.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: {kind} {Text(ratio)}, below {minimum}%"));
        }
    }

    // Rounded down, so that a value below a limit is never shown as the limit.
    private static string Text(Ratio ratio) =>
        string.Create(CultureInfo.InvariantCulture, $"{decimal.Floor(ratio.Percent * 100) / 100:0.00}% ({ratio.Covered}/{ratio.Count})");
}
