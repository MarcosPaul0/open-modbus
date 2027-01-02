using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace OpenModbus.QualityGates;

/// <summary>The lines of the layers, joined over every report added.</summary>
internal sealed partial class CoverageReport
{
    private readonly Dictionary<LineKey, LineCoverage> _lines = [];

    public Coverage Total => Sum(_lines.Values);

    public Coverage Of(string layer) => Sum(_lines.Where(line => line.Key.Layer == layer).Select(line => line.Value));

    /// <returns>Whether the report has a line of one of the layers.</returns>
    public bool Add(string file, IReadOnlyList<string> layers)
    {
        var found = false;
        foreach (var package in XDocument.Load(file).Descendants("package").Where(package => layers.Contains(Text(package, "name"))))
        {
            foreach (var type in package.Descendants("class").Where(type => !IsGenerated(Text(type, "filename"))))
            {
                // The lines below "methods" repeat these.
                foreach (var line in type.Elements("lines").Elements("line"))
                {
                    var key = new LineKey(Text(package, "name"), Text(type, "name"), Path.GetFileName(Text(type, "filename").Replace('\\', '/')), Text(line, "number"));
                    _lines[key] = Read(line).Join(_lines.GetValueOrDefault(key));
                    found = true;
                }
            }
        }

        return found;
    }

    private static bool IsGenerated(string file) => file.Replace('\\', '/').Contains("/obj/", StringComparison.Ordinal);

    private static LineCoverage Read(XElement line)
    {
        var branches = Branches().Match(line.Attribute("condition-coverage")?.Value ?? "");
        return new LineCoverage(
            Text(line, "hits") != "0",
            branches.Success ? int.Parse(branches.Groups["covered"].Value, CultureInfo.InvariantCulture) : 0,
            branches.Success ? int.Parse(branches.Groups["count"].Value, CultureInfo.InvariantCulture) : 0);
    }

    private static string Text(XElement element, string attribute) => element.Attribute(attribute)?.Value ?? "";

    private static Coverage Sum(IEnumerable<LineCoverage> lines)
    {
        var all = lines.ToList();
        return new Coverage(
            new Ratio(all.Count(line => line.IsHit), all.Count),
            new Ratio(all.Sum(line => line.CoveredBranches), all.Sum(line => line.Branches)));
    }

    [GeneratedRegex(@"\((?<covered>\d+)/(?<count>\d+)\)")]
    private static partial Regex Branches();

    private readonly record struct LineKey(string Layer, string Type, string File, string Number);

    private readonly record struct LineCoverage(bool IsHit, int CoveredBranches, int Branches)
    {
        // A report counts the branches of a line and does not name them. The best run is a floor: it never claims too much.
        public LineCoverage Join(LineCoverage other) =>
            new(IsHit || other.IsHit, Math.Max(CoveredBranches, other.CoveredBranches), Math.Max(Branches, other.Branches));
    }
}
