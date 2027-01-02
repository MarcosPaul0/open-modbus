using System.Diagnostics;
using System.Text.RegularExpressions;
using YamlDotNet.RepresentationModel;
using static OpenModbus.Architecture.Tests.QualityGates.WorkflowFile;

namespace OpenModbus.Architecture.Tests.QualityGates;

/// <summary>Checks the workflow that creates a release, which runs for the first time when a mistake is already public.</summary>
public sealed partial class ReleaseWorkflowTests
{
    private const string OnlyTags = "github.ref_type == 'tag'";
    private static readonly string _text = Read(".github/workflows/release.yml");
    private static readonly YamlMappingNode _workflow = Parse(_text);
    private static readonly YamlMappingNode _jobs = Map(_workflow, "jobs");

    [Fact(DisplayName = "REL-30 a tag runs every gate of the pull requests and builds and checks the packages of both systems with its version")]
    public void TagBuildsPackages()
    {
        Assert.Equal(["v*"], Values(Map(Map(_workflow, "on"), "push"), "tags"));
        Assert.Equal("./.github/workflows/quality-gates.yml", Text(Map(_jobs, "quality"), "uses"));
        Assert.Contains("workflow_call", Keys(Map(Parse(Read(".github/workflows/quality-gates.yml")), "on")));
        foreach (var system in new[] { "linux", "windows" })
        {
            Assert.Equal("${{ needs.version.outputs.version }}", Text(Map(Map(_jobs, system), "env"), "VERSION"));
            Assert.Equal(
                [$"bash packaging/{system}/build.sh \"$VERSION\"", $"bash packaging/{system}/check.sh \"$VERSION\" artifacts/packages"],
                Commands(system));
        }
    }

    [Fact(DisplayName = "REL-31 the release is a draft with the sums, and nothing in the workflow publishes it")]
    public void ReleaseIsDraft()
    {
        var commands = Commands("draft").ToList();

        Assert.Equal("bash packaging/sums.sh \"$VERSION\" packages", commands[0]);
        Assert.StartsWith("gh release create \"v$VERSION\" packages/* --draft ", commands[1], StringComparison.Ordinal);
        Assert.Equal(2, commands.Count);
        Assert.Single(ReleaseCommand().Matches(_text));
        Assert.Equal("read", Text(Map(_workflow, "permissions"), "contents"));
        Assert.Equal(["draft"], Keys(_jobs).Where(job => Keys(Map(_jobs, job)).Contains("permissions")));
        Assert.DoesNotContain("secrets", _text);
    }

    [Fact(DisplayName = "REL-32 the release waits for the gates and for both systems, and no failure is tolerated")]
    public void ReleaseNeedsEverything()
    {
        Assert.Equal(["linux", "quality", "version", "windows"], Values(Map(_jobs, "draft"), "needs").Order(StringComparer.Ordinal));

        // A condition that names no status also requires the success of what it waits for.
        Assert.Equal(OnlyTags, Text(Map(_jobs, "draft"), "if"));
        Assert.Equal(OnlyTags, Text(Map(_jobs, "quality"), "if"));
        Assert.DoesNotContain("continue-on-error", _text);
        Assert.DoesNotContain("always()", _text);
    }

    [Theory(DisplayName = "REL-32 the sums fail when a package is missing, and when there is one that nobody expects")]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(-1, 1)]
    public async Task SumsNeedEveryPackage(int change, int exitCode)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The release is joined on Linux.");
        var folder = Directory.CreateTempSubdirectory("openmodbus").FullName;
        try
        {
            string[] packages = ["OpenModbus-1.2.3-x64-setup.exe", "OpenModbus-1.2.3-x86_64.AppImage", "openmodbus_1.2.3_amd64.deb", "other.exe"];
            foreach (var package in packages.Take(3 + change))
            {
                await File.WriteAllTextAsync(Path.Combine(folder, package), package, TestContext.Current.CancellationToken);
            }

            Assert.Equal(exitCode, (await BashAsync("sums.sh", [], "1.2.3", folder)).ExitCode);

            var sums = Path.Combine(folder, "SHA256SUMS.txt");
            Assert.Equal(exitCode == 0 ? 3 : 0, File.Exists(sums) ? (await File.ReadAllLinesAsync(sums, TestContext.Current.CancellationToken)).Length : 0);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory(DisplayName = "REL-33 only a v followed by three numbers is the tag of a release")]
    [InlineData("v1.0.0", "version=1.0.0")]
    [InlineData("v12.0.34", "version=12.0.34")]
    [InlineData("v1.0", null)]
    [InlineData("v1.0.0.0", null)]
    [InlineData("v1.0.0-rc1", null)]
    [InlineData("v01.0.0", null)]
    [InlineData("version", null)]
    public async Task TagHasThreeNumbers(string tag, string? expected)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The release starts on Linux.");

        var (exitCode, output) = await BashAsync("version.sh", new() { ["GITHUB_REF_TYPE"] = "tag", ["GITHUB_REF_NAME"] = tag });

        Assert.Equal((expected is null ? 1 : 0, expected ?? ""), (exitCode, output.Trim()));
        Assert.All(new[] { "quality", "linux", "windows" }, job => Assert.Equal("version", Text(Map(_jobs, job), "needs")));
    }

    [Theory(DisplayName = "REL-34 the guide tells, in both languages, how to install on each system, the warning of Windows, the sum and the serial port")]
    [InlineData("docs/Installation.md", "Windows protected your PC", "README.md")]
    [InlineData("docs/Instalação.md", "O Windows protegeu o computador", "README.pt-BR.md")]
    public void GuideIsComplete(string path, string warning, string readme)
    {
        var guide = Read(path);

        Assert.All(
            [warning, "x64-setup.exe", "apt install ./openmodbus_", "x86_64.AppImage", "Get-FileHash", "sha256sum --check", "SHA256SUMS.txt", "dialout", "uucp"],
            needed => Assert.Contains(needed, guide));
        Assert.Contains($"]({path})", Read(readme));
    }

    [Fact(DisplayName = "REL-30 the check of the installer uses a temporary folder that exists in the Git Bash of Windows")]
    public async Task WindowsCheckHasTemporaryFolder()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only bash is needed.");
        var choice = Read("packaging/windows/check.sh").Split('\n').Single(line => line.Contains("temporary=", StringComparison.Ordinal));
        using var process = Process.Start(new ProcessStartInfo("bash", ["-c", $"unset TMPDIR; {choice}; echo $temporary"])
        {
            RedirectStandardOutput = true,
            Environment = { ["OS"] = "Windows_NT" },
        })!;

        Assert.Equal("/tmp", (await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken)).Trim());
    }

    private static IEnumerable<string> Commands(string job) =>
        ((YamlSequenceNode)Map(_jobs, job).Children["steps"]).Children.Cast<YamlMappingNode>()
            .Where(step => Keys(step).Contains("run")).Select(step => Text(step, "run"));

    private static async Task<(int ExitCode, string Output)> BashAsync(string script, Dictionary<string, string> environment, params string[] arguments)
    {
        var start = new ProcessStartInfo("bash", [Path.Combine(Repository.Root, "packaging", script), .. arguments])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var (name, value) in environment)
        {
            start.Environment[name] = value;
        }

        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await errors;
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, output);
    }

    [GeneratedRegex(@"gh release|gh api")]
    private static partial Regex ReleaseCommand();
}
