namespace OpenModbus.Architecture.Tests;

/// <summary>What the table of architecture.md lets the project file of each layer reference.</summary>
internal static class LayerRules
{
    private static readonly Dictionary<string, string[]> _allowedProjects = new()
    {
        ["OpenModbus.Domain"] = [],
        ["OpenModbus.Application"] = ["OpenModbus.Domain"],
        ["OpenModbus.Infrastructure"] = ["OpenModbus.Application", "OpenModbus.Domain"],
        ["OpenModbus.Desktop"] = ["OpenModbus.Application", "OpenModbus.Domain", "OpenModbus.Infrastructure"],
    };

    // The outer layers exist to use libraries, so only the inner ones have a closed list.
    private static readonly Dictionary<string, string[]> _allowedPackages = new()
    {
        ["OpenModbus.Domain"] = [],
        ["OpenModbus.Application"] = ["Microsoft.Extensions.DependencyInjection.Abstractions"],
    };

    public static IEnumerable<string> ProjectViolations(string layer, IEnumerable<string> references) =>
        Violations(layer, references, _allowedProjects[layer]);

    public static IEnumerable<string> PackageViolations(string layer, IEnumerable<string> references) =>
        _allowedPackages.TryGetValue(layer, out var allowed) ? Violations(layer, references, allowed) : [];

    private static IEnumerable<string> Violations(string layer, IEnumerable<string> references, string[] allowed) =>
        references.Except(allowed, StringComparer.OrdinalIgnoreCase).Select(reference => $"{layer} -> {reference}");
}
