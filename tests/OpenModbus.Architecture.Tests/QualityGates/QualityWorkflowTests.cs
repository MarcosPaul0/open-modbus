using System.Text.Json;
using System.Text.RegularExpressions;
using YamlDotNet.RepresentationModel;

namespace OpenModbus.Architecture.Tests.QualityGates;

/// <summary>Checks the workflow that judges the pull requests, because a mistake there leaves every gate open in silence.</summary>
public sealed partial class QualityWorkflowTests
{
    private const string FinalJob = "quality-gates";
    private static readonly string[] _gates = ["coverage", "duplication", "layers", "lint", "tests"];
    private static readonly string _text = Read(".github/workflows/quality-gates.yml");
    private static readonly YamlMappingNode _workflow = Parse(_text);
    private static readonly YamlMappingNode _jobs = Map(_workflow, "jobs");

    [Fact(DisplayName = "GATE-01 pull requests to main and develop run the five gates")]
    public void PullRequestsRunEveryGate()
    {
        var pullRequest = Map(Map(_workflow, "on"), "pull_request");

        // Without "types", GitHub runs it when the pull request is opened, reopened or receives commits.
        Assert.Equal(["branches"], Keys(pullRequest));
        Assert.Equal(["develop", "main"], Values(pullRequest, "branches").Order());
        Assert.Equal(_gates.Append(FinalJob).Order(StringComparer.Ordinal), Keys(_jobs).Order(StringComparer.Ordinal));
    }

    [Fact(DisplayName = "GATE-02 only coverage waits for another gate, and one failed part does not stop the others")]
    public void GatesAreIndependent()
    {
        Assert.Equal(["coverage"], _gates.Where(gate => Keys(Map(_jobs, gate)).Contains("needs")));
        Assert.Equal("tests", Text(Map(_jobs, "coverage"), "needs"));
        Assert.Equal("false", Text(Map(Map(_jobs, "tests"), "strategy"), "fail-fast"));
    }

    [Fact(DisplayName = "GATE-03 the final check always runs and accepts only the success of every gate")]
    public void FinalCheckNeedsEveryGate()
    {
        var final = Map(_jobs, FinalJob);
        var step = Assert.Single(Steps(FinalJob));

        Assert.Equal("${{ always() }}", Text(final, "if"));
        Assert.Equal(_gates, Values(final, "needs").Order(StringComparer.Ordinal));
        Assert.Equal("${{ join(needs.*.result, ' ') }}", Text(Map(step, "env"), "RESULTS"));
        Assert.Equal($"test \"$RESULTS\" = \"{string.Join(' ', _gates.Select(_ => "success"))}\"", Text(step, "run"));
    }

    [Fact(DisplayName = "GATE-03 no gate tolerates an error, and only the final job has a condition")]
    public void NoGateHidesItsFailure()
    {
        Assert.DoesNotContain("continue-on-error", _text);
        Assert.All(_gates, gate => Assert.DoesNotContain("if", Keys(Map(_jobs, gate))));
    }

    [Fact(DisplayName = "GATE-04 the workflow only reads the repository and uses no secret")]
    public void WorkflowOnlyReads()
    {
        var permissions = Map(_workflow, "permissions");

        Assert.Equal(["contents"], Keys(permissions));
        Assert.Equal("read", Text(permissions, "contents"));
        Assert.All(Keys(_jobs), job => Assert.DoesNotContain("permissions", Keys(Map(_jobs, job))));
        Assert.DoesNotContain("secrets", _text);
        Assert.DoesNotContain("github.token", _text);
        Assert.DoesNotContain("pull_request_target", _text);
    }

    [Fact(DisplayName = "GATE-05 the last part of the tests leaves out exactly what the other parts run")]
    public void EveryTestIsInOnePart()
    {
        var parts = Parts();
        var remaining = parts["remaining"];
        var named = parts.Where(part => part.Key != "remaining").SelectMany(part => part.Value).ToList();

        Assert.All(remaining, filter => Assert.Equal("--filter-not-class", filter.Option));
        Assert.All(named, filter => Assert.Equal("--filter-class", filter.Option));
        Assert.Equal(named.Select(filter => filter.Class).Order(StringComparer.Ordinal), remaining.Select(filter => filter.Class).Order(StringComparer.Ordinal));
        Assert.Equal(named.Count, named.Select(filter => filter.Class).Distinct().Count());
    }

    [Fact(DisplayName = "GATE-05 every part runs the whole solution, and each class that it names exists")]
    public void PartsNameExistingClasses()
    {
        var command = Assert.Single(Commands("tests"));
        var classes = Repository.SourceFiles("tests/OpenModbus.Desktop.Screens.Tests", "*Tests.cs")
            .Select(path => $"OpenModbus.Desktop.Screens.Tests.{Path.GetFileName(Path.GetDirectoryName(path))}.{Path.GetFileNameWithoutExtension(path)}")
            .ToList();

        Assert.StartsWith("dotnet test --solution OpenModbus.slnx ", command);
        Assert.All(Parts().Values.SelectMany(filters => filters), filter =>
            Assert.Contains(classes, name => filter.Class.EndsWith(".*", StringComparison.Ordinal)
                ? name.StartsWith(filter.Class[..^1], StringComparison.Ordinal)
                : name == filter.Class));
    }

    [Fact(DisplayName = "GATE-06 a failed test fails its part: only the exit code of an empty project is accepted")]
    public void FailedTestsAreNotIgnored() =>
        Assert.Equal(["8"], IgnoredExitCode().Matches(_text).Select(match => match.Groups["code"].Value));

    [Fact(DisplayName = "GATE-07 lint builds, with warnings as errors, and verifies the format")]
    public void LintBuildsAndVerifiesFormat() =>
        Assert.Equal(["dotnet build OpenModbus.slnx", "dotnet format OpenModbus.slnx --verify-no-changes"], Commands("lint"));

    [Fact(DisplayName = "GATE-12 the coverage gate receives the result of every part")]
    public void CoverageReceivesEveryPart()
    {
        var folders = Assert.Single(Commands("coverage")).Split(" -- ")[1].Split(' ');

        Assert.Equal(Parts().Keys.Select(part => $"TestResults/coverage-{part}").Order(), folders.Order());
    }

    [Fact(DisplayName = "GATE-13 src and tests are judged apart, with at most 3% of lines in blocks of 50 tokens or more")]
    public void DuplicationHasLimits()
    {
        var limits = JsonDocument.Parse(Read(".jscpd.json")).RootElement;

        Assert.Equal(3, limits.GetProperty("threshold").GetDecimal());
        Assert.Equal(50, limits.GetProperty("minTokens").GetInt32());
        Assert.Equal(1, limits.GetProperty("minLines").GetInt32());
        Assert.Equal(["**/bin/**", "**/obj/**"], limits.GetProperty("ignore").EnumerateArray().Select(path => path.GetString()!));
        Assert.Equal(["src", "tests"], Commands("duplication").Select(command => command.Split(' ')[^1]));
    }

    [Fact(DisplayName = "GATE-17 every command of a gate is documented in CLAUDE.md")]
    public void CommandsAreDocumented()
    {
        // The pull request adds only the part of the tests and the folders of the results.
        var documented = Read("CLAUDE.md").Split('\n').Select(line => line.Split("  ")[0].Trim())
            .Where(line => line.StartsWith("dotnet ", StringComparison.Ordinal) || line.StartsWith("npx ", StringComparison.Ordinal))
            .ToHashSet();

        Assert.All(_gates.SelectMany(Commands), command =>
            Assert.Contains(command.Split(" ${{")[0].Split("/coverage-")[0], documented));
    }

    private static Dictionary<string, List<(string Option, string Class)>> Parts() =>
        ((YamlSequenceNode)Map(Map(Map(_jobs, "tests"), "strategy"), "matrix").Children["include"]).Children
            .Cast<YamlMappingNode>()
            .ToDictionary(
                part => Text(part, "part"),
                part => Text(part, "filter").Split(' ', StringSplitOptions.RemoveEmptyEntries).Chunk(2).Select(pair => (pair[0], pair[1])).ToList());

    private static IEnumerable<string> Commands(string job) =>
        Steps(job).Where(step => Keys(step).Contains("run")).Select(step => Text(step, "run"));

    private static IEnumerable<YamlMappingNode> Steps(string job) =>
        ((YamlSequenceNode)Map(_jobs, job).Children["steps"]).Children.Cast<YamlMappingNode>();

    private static YamlMappingNode Map(YamlMappingNode node, string key) => (YamlMappingNode)node.Children[key];

    private static string Text(YamlMappingNode node, string key) => ((YamlScalarNode)node.Children[key]).Value!;

    private static IEnumerable<string> Values(YamlMappingNode node, string key) =>
        ((YamlSequenceNode)node.Children[key]).Children.Select(value => ((YamlScalarNode)value).Value!);

    private static IEnumerable<string> Keys(YamlMappingNode node) => node.Children.Keys.Select(key => ((YamlScalarNode)key).Value!);

    private static YamlMappingNode Parse(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        return (YamlMappingNode)stream.Documents[0].RootNode;
    }

    private static string Read(string path) => File.ReadAllText(Path.Combine(Repository.Root, path));

    [GeneratedRegex(@"--ignore-exit-code (?<code>\S+)")]
    private static partial Regex IgnoredExitCode();
}
