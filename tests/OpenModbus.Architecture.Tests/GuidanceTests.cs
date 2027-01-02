using System.Text.RegularExpressions;

namespace OpenModbus.Architecture.Tests;

public sealed partial class GuidanceTests
{
    private const string RulesFolder = ".claude/rules";

    private static readonly string[] _rules =
        ["architecture.md", "code-style.md", "domain-modeling.md", "folder-structure.md", "testing.md", "ui-components.md"];

    [Fact(DisplayName = "FOUND-12 CLAUDE.md links to every file in the rules folder")]
    public void ClaudeFileLinksToEveryRule()
    {
        var links = LocalLinks(Read("CLAUDE.md")).ToList();

        Assert.All(RuleFiles(), rule => Assert.Contains($"{RulesFolder}/{rule}", links));
    }

    [Fact(DisplayName = "FOUND-13 the rules folder has the six rule files")]
    public void RulesFolderIsComplete() => Assert.Equal(_rules, RuleFiles());

    [Fact(DisplayName = "FOUND-14 every local link in CLAUDE.md and in the rules leads to a file")]
    public void LinksAreValid()
    {
        Violations.AssertNone(BrokenLinks(Read("CLAUDE.md"), Repository.Root));
        Assert.All(RuleFiles(), rule =>
            Violations.AssertNone(BrokenLinks(Read($"{RulesFolder}/{rule}"), Path.Combine(Repository.Root, RulesFolder))));
    }

    [Theory(DisplayName = "FOUND-14 every local link and image in the README and in the installation guide leads to a file")]
    [InlineData("README.md")]
    [InlineData("README.pt-BR.md")]
    [InlineData("docs/Installation.md")]
    [InlineData("docs/Instalação.md")]
    public void PublicLinksAreValid(string document) =>
        Violations.AssertNone(BrokenLinks(Read(document), Path.Combine(Repository.Root, Path.GetDirectoryName(document)!)));

    [Fact(DisplayName = "FOUND-14 a link to a missing file is named")]
    public void BrokenLinkIsNamed()
    {
        const string Document = "[ok](CLAUDE.md) [section](CLAUDE.md#rules) [web](https://example.com) [gone](missing.md) [spaces](<also missing.md>)";

        Assert.Equal(["missing.md", "also missing.md"], BrokenLinks(Document, Repository.Root));
    }

    [Fact(DisplayName = "FOUND-15 folder-structure.md lists every project")]
    public void EveryProjectIsDocumented()
    {
        var projects = Repository.Projects("src").Concat(Repository.Projects("tests")).Select(path => Path.GetFileNameWithoutExtension(path));

        Violations.AssertNone(UndocumentedProjects(projects, Read($"{RulesFolder}/folder-structure.md")));
    }

    [Fact(DisplayName = "FOUND-15 a project missing from folder-structure.md is named")]
    public void UndocumentedProjectIsNamed() =>
        Assert.Equal(["OpenModbus.Domain"], UndocumentedProjects(["OpenModbus.Domain", "OpenModbus.Domain.Tests"], "  OpenModbus.Domain.Tests/  rules"));

    private static string Read(string path) => File.ReadAllText(Path.Combine(Repository.Root, path));

    private static IEnumerable<string> RuleFiles() =>
        Directory.EnumerateFiles(Path.Combine(Repository.Root, RulesFolder)).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal);

    private static IEnumerable<string> LocalLinks(string markdown) =>
        MarkdownLink().Matches(markdown)
            .Select(match => match.Groups["target"].Value.Split('#')[0])
            .Where(target => target.Length > 0 && !target.Contains("://", StringComparison.Ordinal));

    private static IEnumerable<string> BrokenLinks(string markdown, string folder) =>
        LocalLinks(markdown).Where(target => !Path.Exists(Path.Combine(folder, target)));

    // A project is listed as a folder in the tree: its name followed by a slash.
    private static IEnumerable<string> UndocumentedProjects(IEnumerable<string> projects, string document) =>
        projects.Where(project => !document.Contains($" {project}/ ", StringComparison.Ordinal));

    [GeneratedRegex(@"\]\((?:<(?<target>[^>]+)>|(?<target>[^)\s]+))\)")]
    private static partial Regex MarkdownLink();
}
