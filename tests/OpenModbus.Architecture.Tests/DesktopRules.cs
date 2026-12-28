using System.Text.RegularExpressions;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;

namespace OpenModbus.Architecture.Tests;

/// <summary>
/// The dependency rules inside Desktop. Each rule compares full names below a root namespace,
/// so the tests can run the same rules over samples that break them.
/// </summary>
internal sealed partial class DesktopRules(string product)
{
    private readonly string _desktop = $"{product}.Desktop.";
    private readonly string _infrastructure = $"{product}.Infrastructure.";

    public static IReadOnlyList<Dependency> CompiledDependencies(System.Reflection.Assembly assembly) =>
        [.. new ArchLoader().LoadAssembly(assembly).Build().Types
            .SelectMany(type => type.Dependencies)
            .Select(dependency => new Dependency(dependency.Origin.FullName, dependency.Target.FullName))
            .Distinct()];

    /// <summary>Dependencies of a XAML file, which may compile to no type of its own.</summary>
    /// <param name="relativePath">Path below the Desktop project, with forward slashes.</param>
    public IEnumerable<Dependency> XamlDependencies(string relativePath, string xaml)
    {
        var origin = _desktop + relativePath.Replace('/', '.');
        var namespaces = XamlNamespace().Matches(xaml).Select(match => match.Groups["name"].Value + ".");
        var files = XamlResource().Matches(xaml).Select(match =>
            $"{match.Groups["assembly"].Value}.{match.Groups["path"].Value.Replace('/', '.')}");
        return namespaces.Concat(files).Select(target => new Dependency(origin, target));
    }

    public IEnumerable<string> InfrastructureViolations(IEnumerable<Dependency> dependencies) =>
        dependencies
            .Where(d => d.Origin.StartsWith(_desktop, StringComparison.Ordinal)
                && !d.Origin.StartsWith(_desktop + "Composition.", StringComparison.Ordinal)
                && d.Target.StartsWith(_infrastructure, StringComparison.Ordinal))
            .Select(d => d.ToString());

    public IEnumerable<string> FolderViolations(IEnumerable<Dependency> dependencies) =>
        dependencies.Where(BreaksFolderRules).Select(d => d.ToString());

    private bool BreaksFolderRules(Dependency dependency)
    {
        var ui = _desktop + "Components.Ui.";
        var shared = _desktop + "Components.Shared.";
        var (origin, target) = dependency;

        if (origin.StartsWith(ui, StringComparison.Ordinal))
        {
            // Ui knows nothing about the product, so Domain and Application are out as well.
            return target.StartsWith(product + ".", StringComparison.Ordinal) && !target.StartsWith(ui, StringComparison.Ordinal);
        }

        if (origin.StartsWith(shared, StringComparison.Ordinal))
        {
            return target.StartsWith(_desktop, StringComparison.Ordinal)
                && !target.StartsWith(ui, StringComparison.Ordinal)
                && !target.StartsWith(shared, StringComparison.Ordinal);
        }

        return ScreenOf(origin) is { } screen
            && ScreenOf(target) is { } other
            && screen != other
            && target.StartsWith($"{_desktop}Screens.{other}.Components.", StringComparison.Ordinal);
    }

    private string? ScreenOf(string fullName)
    {
        var screens = _desktop + "Screens.";
        return fullName.StartsWith(screens, StringComparison.Ordinal) ? fullName[screens.Length..].Split('.')[0] : null;
    }

    [GeneratedRegex("""(?:using|clr-namespace):(?<name>[\w.]+)""")]
    private static partial Regex XamlNamespace();

    [GeneratedRegex("""avares://(?<assembly>[\w.]+)/(?<path>[\w./-]+)""")]
    private static partial Regex XamlResource();
}

internal sealed record Dependency(string Origin, string Target)
{
    public override string ToString() => $"{Origin} -> {Target}";
}
