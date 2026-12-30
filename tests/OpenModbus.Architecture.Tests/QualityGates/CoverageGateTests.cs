using OpenModbus.QualityGates;

namespace OpenModbus.Architecture.Tests.QualityGates;

public sealed class CoverageGateTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("openmodbus-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact(DisplayName = "GATE-09 GATE-10 coverage exactly at the limits passes")]
    public void LimitsPass()
    {
        Report("run", CoverageGate.Layers.Select(layer => Package(layer, lines: 90, branches: 85)));

        var (exitCode, output) = Run("run");

        Assert.True(exitCode == 0, output);
        Assert.Contains("Total: lines 90.00% (360/400), branches 85.00% (340/400)", output);
    }

    [Theory(DisplayName = "GATE-09 one layer below 90% of lines fails and is named, although the total is above")]
    [MemberData(nameof(Layers))]
    public void LowLinesFail(string low)
    {
        Report("run", CoverageGate.Layers.Select(layer => Package(layer, lines: layer == low ? 89 : 100, branches: 100)));

        AssertFails([$"FAILED {low}: lines 89.00% (89/100), below 90%"], "run");
    }

    [Theory(DisplayName = "GATE-10 one layer below 85% of branches fails and is named, although the total is above")]
    [MemberData(nameof(Layers))]
    public void LowBranchesFail(string low)
    {
        Report("run", CoverageGate.Layers.Select(layer => Package(layer, lines: 100, branches: layer == low ? 84 : 100)));

        AssertFails([$"FAILED {low}: branches 84.00% (84/100), below 85%"], "run");
    }

    [Fact(DisplayName = "GATE-09 GATE-10 a total below the limits is named")]
    public void LowTotalFails()
    {
        Report("run", CoverageGate.Layers.Select(layer => Package(layer, lines: 89, branches: 84)));

        var output = Run("run").Output;

        Assert.Contains("FAILED Total: lines 89.00% (356/400), below 90%", output);
        Assert.Contains("FAILED Total: branches 84.00% (336/400), below 85%", output);
    }

    [Fact(DisplayName = "GATE-11 a line that only one of the runs covers is covered")]
    public void RunsAreJoined()
    {
        // Each run covers one half of the lines, and together they cover all of them.
        Report("first", CoverageGate.Layers.Select(layer => Package(layer, lines: 50, branches: 100)));
        Report("second", CoverageGate.Layers.Select(layer => Package(layer, lines: 50, branches: 100, fromTheEnd: true)));

        var (exitCode, output) = Run("first", "second");

        Assert.True(exitCode == 0, output);
        Assert.Contains("Total: lines 100.00% (400/400)", output);
    }

    [Fact(DisplayName = "GATE-11 generated code and code outside the layers do not count")]
    public void GeneratedCodeIsLeftOut()
    {
        Report("run",
        [
            .. CoverageGate.Layers.Select(layer => Package(layer, lines: 100, branches: 100)),
            Package("OpenModbus.Domain", lines: 0, branches: 0, file: "/r/src/OpenModbus.Domain/obj/Debug/Regex.g.cs"),
            Package("OpenModbus.Simulator", lines: 0, branches: 0),
        ]);

        var (exitCode, output) = Run("run");

        Assert.True(exitCode == 0, output);
        Assert.Contains("Total: lines 100.00% (400/400)", output);
    }

    [Fact(DisplayName = "GATE-12 a run without a folder, without a report or with an empty report fails")]
    public void MissingResultFails()
    {
        Report("run", CoverageGate.Layers.Select(layer => Package(layer, lines: 100, branches: 100)));
        Directory.CreateDirectory(Path.Combine(_root, "nothing"));
        Report("empty", []);

        AssertFails(
            [.. new[] { "absent", "nothing", "empty" }.Select(name => $"FAILED {Path.Combine(_root, name)}: no coverage result of a layer")],
            "run", "absent", "nothing", "empty");
    }

    [Fact(DisplayName = "GATE-12 a report cut in the middle fails")]
    public void UnreadableResultFails()
    {
        Report("run", CoverageGate.Layers.Select(layer => Package(layer, lines: 100, branches: 100)));
        Directory.CreateDirectory(Path.Combine(_root, "cut"));
        var broken = Path.Combine(_root, "cut", "result.cobertura.xml");
        File.WriteAllText(broken, "<coverage><packages>");

        AssertFails([$"FAILED {broken}: not a readable coverage result"], "run", "cut");
    }

    [Theory(DisplayName = "GATE-12 a layer that is absent from the results is named")]
    [MemberData(nameof(Layers))]
    public void MissingLayerFails(string missing)
    {
        Report("run", CoverageGate.Layers.Where(layer => layer != missing).Select(layer => Package(layer, lines: 100, branches: 100)));

        AssertFails([$"FAILED {missing}: absent from the coverage results"], "run");
    }

    [Fact(DisplayName = "GATE-12 the gate fails when no folder is given")]
    public void NoFolderFails() => Assert.Equal(1, Run().ExitCode);

    [Fact(DisplayName = "GATE-12 the gate knows every layer under src")]
    public void EveryLayerIsKnown() =>
        Assert.Equal(
            Repository.Projects("src").Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.Ordinal),
            CoverageGate.Layers.Order(StringComparer.Ordinal));

    public static TheoryData<string> Layers => [.. CoverageGate.Layers];

    private void AssertFails(string[] failures, params string[] folders)
    {
        var (exitCode, output) = Run(folders);

        Assert.Equal(1, exitCode);
        Assert.Equal(failures, output.Split(Environment.NewLine).Where(line => line.StartsWith("FAILED", StringComparison.Ordinal)));
    }

    private (int ExitCode, string Output) Run(params string[] folders)
    {
        using var output = new StringWriter();
        var exitCode = CoverageGate.Run([.. folders.Select(folder => Path.Combine(_root, folder))], output);
        return (exitCode, output.ToString());
    }

    private void Report(string folder, IEnumerable<string> packages)
    {
        Directory.CreateDirectory(Path.Combine(_root, folder));
        File.WriteAllText(
            Path.Combine(_root, folder, "result.cobertura.xml"),
            $"<coverage><packages>{string.Concat(packages)}</packages></coverage>");
    }

    /// <summary>A layer with 100 lines of one branch each, of which the given numbers are covered.</summary>
    private static string Package(string name, int lines, int branches, bool fromTheEnd = false, string? file = null)
    {
        var all = Enumerable.Range(1, 100).Select(number =>
        {
            var hits = (fromTheEnd ? number > 100 - lines : number <= lines) ? 1 : 0;
            var covered = number <= branches ? 1 : 0;
            return $"""<line number="{number}" hits="{hits}" branch="True" condition-coverage="{covered * 100}% ({covered}/1)" />""";
        });
        return $"""<package name="{name}"><classes><class name="{name}.Sample" filename="{file ?? $"/r/src/{name}/Sample.cs"}"><lines>{string.Concat(all)}</lines></class></classes></package>""";
    }
}
