using System.Xml.Linq;

namespace OpenModbus.Architecture.Tests;

public sealed class SolutionTests
{
    public static TheoryData<string> AllProjects =>
        [.. Repository.Projects("src").Concat(Repository.Projects("tests"))
            .Select(path => Path.GetFileNameWithoutExtension(path))];

    [Fact(DisplayName = "FOUND-01 the solution has exactly the four layer projects under src, targeting net10.0")]
    public void SolutionHasFourLayers()
    {
        string[] expected =
        [
            "src/OpenModbus.Application/OpenModbus.Application.csproj",
            "src/OpenModbus.Desktop/OpenModbus.Desktop.csproj",
            "src/OpenModbus.Domain/OpenModbus.Domain.csproj",
            "src/OpenModbus.Infrastructure/OpenModbus.Infrastructure.csproj",
        ];

        var inSolution = XDocument.Load(Path.Combine(Repository.Root, "OpenModbus.slnx"))
            .Descendants("Project")
            .Select(project => project.Attribute("Path")!.Value)
            .Where(path => path.StartsWith("src/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected, inSolution);
        Assert.Equal(expected.Length, Repository.Projects("src").Count);
        Assert.All(Repository.Projects("src"), path =>
            Assert.Equal("net10.0", Repository.Evaluated[Path.GetFileNameWithoutExtension(path)].TargetFramework));
    }

    [Theory(DisplayName = "GATE-07 a warning of a tool other than the compiler, such as Avalonia's XAML, is a build error")]
    [MemberData(nameof(AllProjects))]
    public void ToolWarningsAreErrors(string projectName) =>
        Assert.Equal("true", Repository.Evaluated[projectName].MSBuildTreatWarningsAsErrors);

    [Theory(DisplayName = "FOUND-02 every compiler warning is a build error")]
    [MemberData(nameof(AllProjects))]
    public void WarningsAreErrors(string projectName)
    {
        var project = Repository.Evaluated[projectName];

        Assert.Equal("true", project.TreatWarningsAsErrors);
        Assert.DoesNotContain("CS", project.WarningsNotAsErrors);
        // The SDK itself suppresses 1701 and 1702.
        Assert.Equal(["1701", "1702"], project.NoWarn.Split(';', StringSplitOptions.RemoveEmptyEntries).Distinct().Order());
    }
}
