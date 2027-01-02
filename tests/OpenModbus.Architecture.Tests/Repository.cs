using System.Diagnostics;
using System.Text.Json;

namespace OpenModbus.Architecture.Tests;

/// <summary>Reads the repository on disk and the projects as MSBuild evaluates them.</summary>
internal static class Repository
{
    public static string Root { get; } = FindRoot();

    public static IReadOnlyList<string> Projects(string folder) =>
        [.. Directory.EnumerateFiles(Path.Combine(Root, folder), "*.csproj", SearchOption.AllDirectories).Order()];

    /// <summary>Files below a folder, without build output.</summary>
    public static IEnumerable<string> SourceFiles(string folder, string pattern) =>
        Directory.EnumerateFiles(Path.Combine(Root, folder), pattern, SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(Root, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    /// <summary>Every project by file name, evaluated once and in parallel because each evaluation starts MSBuild.</summary>
    public static IReadOnlyDictionary<string, Project> Evaluated => _evaluated.Value;

    private static readonly Lazy<IReadOnlyDictionary<string, Project>> _evaluated = new(() =>
        Projects("src").Concat(Projects("tests"))
            .AsParallel()
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path), Evaluate));

    private static Project Evaluate(string projectPath)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            ArgumentList =
            {
                "msbuild",
                projectPath,
                "-getProperty:TargetFramework,TreatWarningsAsErrors,MSBuildTreatWarningsAsErrors,WarningsNotAsErrors,NoWarn",
                "-getItem:ProjectReference,PackageReference",
            },
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, output);

        var json = JsonDocument.Parse(output).RootElement;
        var properties = json.GetProperty("Properties");
        var items = json.GetProperty("Items");
        return new Project(
            properties.GetProperty("TargetFramework").GetString()!,
            properties.GetProperty("TreatWarningsAsErrors").GetString()!,
            properties.GetProperty("MSBuildTreatWarningsAsErrors").GetString()!,
            properties.GetProperty("WarningsNotAsErrors").GetString()!,
            properties.GetProperty("NoWarn").GetString()!,
            [.. Identities(items, "ProjectReference").Select(path => Path.GetFileNameWithoutExtension(path)).Order()],
            [.. Identities(items, "PackageReference").Order()]);
    }

    private static IEnumerable<string> Identities(JsonElement items, string kind) =>
        items.GetProperty(kind).EnumerateArray().Select(item => item.GetProperty("Identity").GetString()!);

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "OpenModbus.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("OpenModbus.slnx was not found above the tests.");
        }

        return folder.FullName;
    }
}

internal sealed record Project(
    string TargetFramework,
    string TreatWarningsAsErrors,
    string MSBuildTreatWarningsAsErrors,
    string WarningsNotAsErrors,
    string NoWarn,
    IReadOnlyList<string> ProjectReferences,
    IReadOnlyList<string> PackageReferences);
