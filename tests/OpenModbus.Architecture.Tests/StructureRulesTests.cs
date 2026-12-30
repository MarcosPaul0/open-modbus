namespace OpenModbus.Architecture.Tests;

public sealed class StructureRulesTests
{
    private const string Folder = "OpenModbus.Domain/Variables";

    [Fact(DisplayName = "STRUCT-01 every file is in a kind folder of its context, technology or screen")]
    public void FilesAreInKindFolders() =>
        Violations.AssertNone(Files("*.cs").Concat(Files("*.axaml")).SelectMany(file => StructureRules.FolderViolations(file.Path)));

    [Theory(DisplayName = "STRUCT-01 a file outside the kind folders is named")]
    [InlineData("OpenModbus.Domain/Variables/Quality.cs")]
    [InlineData("OpenModbus.Domain/Variables/Helpers/Rounding.cs")]
    [InlineData("OpenModbus.Domain/Variables/Services/Deeper/Rounding.cs")]
    [InlineData("OpenModbus.Domain/Variables/Ports/IClock.cs")]
    [InlineData("OpenModbus.Application/Configuration/Workspace.cs")]
    [InlineData("OpenModbus.Application/Configuration/Entities/Workspace.cs")]
    [InlineData("OpenModbus.Infrastructure/Modbus/Deadline.cs")]
    [InlineData("OpenModbus.Infrastructure/Modbus/Sqlite/Deadline.cs")]
    [InlineData("OpenModbus.Desktop/Screens/Reading/ReadingViewModel.cs")]
    [InlineData("OpenModbus.Desktop/Screens/Reading/Services/Rows.cs")]
    public void MisplacedFileIsNamed(string path) => Assert.Equal([path], StructureRules.FolderViolations(path));

    [Theory(DisplayName = "STRUCT-01 a file of a whole layer, a shared file of the persistence, a view and a component are accepted")]
    [InlineData("OpenModbus.Domain/Result.cs")]
    [InlineData("OpenModbus.Infrastructure/Persistence/StoredVariable.cs")]
    [InlineData("OpenModbus.Desktop/Screens/Reading/ReadingView.axaml.cs")]
    [InlineData("OpenModbus.Desktop/Screens/Reading/Components/BitRow/BitRow.axaml")]
    [InlineData("OpenModbus.Desktop/Shell/MainWindow.axaml.cs")]
    public void FileInPlaceIsAccepted(string path) => Assert.Empty(StructureRules.FolderViolations(path));

    [Fact(DisplayName = "STRUCT-02 every enum of a context or a screen is in Enums, with nothing but extensions beside it")]
    public void EnumsAreInEnums() =>
        Violations.AssertNone(Files("*.cs").SelectMany(file => StructureRules.EnumViolations(file.Path, file.Source)));

    [Theory(DisplayName = "STRUCT-02 an enum outside Enums, or something else inside, is named")]
    [InlineData("OpenModbus.Domain/Variables/Services/Quality.cs", "public enum Quality")]
    [InlineData("OpenModbus.Desktop/Screens/Variables/Models/Kind.cs", "internal enum Kind")]
    [InlineData("OpenModbus.Domain/Variables/Enums/Variable.cs", "public sealed record Variable")]
    [InlineData("OpenModbus.Domain/Variables/Enums/Mixed.cs", "public enum Quality\n{\n}\n\npublic static class Mixed")]
    public void MisplacedEnumIsNamed(string path, string source) => Assert.Equal([path], StructureRules.EnumViolations(path, source));

    [Theory(DisplayName = "STRUCT-02 an enum and its extensions are accepted in Enums")]
    [InlineData("public enum Quality")]
    [InlineData("public static class QualityExtensions")]
    public void EnumIsAccepted(string source) => Assert.Empty(StructureRules.EnumViolations($"{Folder}/Enums/Quality.cs", source));

    [Fact(DisplayName = "STRUCT-03 every interface of Application is in Ports, with nothing else beside it")]
    public void InterfacesAreInPorts() =>
        Violations.AssertNone(Files("*.cs").SelectMany(file => StructureRules.PortViolations(file.Path, file.Source)));

    [Theory(DisplayName = "STRUCT-03 an interface outside Ports, or something else inside, is named")]
    [InlineData("OpenModbus.Application/Connections/Services/IModbusConnector.cs", "public interface IModbusConnector")]
    [InlineData("OpenModbus.Application/Connections/Ports/Connector.cs", "public sealed class Connector")]
    public void MisplacedInterfaceIsNamed(string path, string source) => Assert.Equal([path], StructureRules.PortViolations(path, source));

    [Fact(DisplayName = "STRUCT-04 no namespace includes a kind folder")]
    public void NamespacesStopAtTheContext() =>
        Violations.AssertNone(Files("*.cs").SelectMany(file => StructureRules.NamespaceViolations(file.Path, file.Source)));

    [Theory(DisplayName = "STRUCT-04 a namespace that includes the kind folder is named")]
    [InlineData("OpenModbus.Domain/Variables/Enums/Quality.cs", "OpenModbus.Domain.Variables.Enums")]
    [InlineData("OpenModbus.Infrastructure/Persistence/Json/JsonProfileFile.cs", "OpenModbus.Infrastructure.Persistence.Json")]
    [InlineData("OpenModbus.Desktop/Screens/Reading/Models/ReadRow.cs", "OpenModbus.Desktop.Screens.Reading.Models")]
    public void NamespaceWithKindIsNamed(string path, string name) =>
        Assert.Equal([path], StructureRules.NamespaceViolations(path, $"namespace {name};"));

    [Fact(DisplayName = "STRUCT-05 folder-structure.md describes every kind folder")]
    public void KindFoldersAreDocumented()
    {
        var documented = StructureRules.DocumentedFolders(File.ReadAllText(Path.Combine(Repository.Root, ".claude/rules/folder-structure.md")));
        var existing = Files("*.cs").Select(file => StructureRules.KindFolderOf(file.Path)).OfType<string>().Distinct().ToList();

        Assert.NotEmpty(existing);
        Violations.AssertNone(existing.Where(folder => !documented.Contains(folder)));
    }

    [Fact(DisplayName = "STRUCT-05 a folder counts as described only below its own context")]
    public void DocumentedFolderHasItsParents()
    {
        const string Document = "src/\n  OpenModbus.Domain/   rules\n    Variables/\n      Enums/   enums\n    Reading/\n";

        var documented = StructureRules.DocumentedFolders(Document);

        Assert.Contains($"src/{Folder}/Enums", documented);
        Assert.DoesNotContain("src/OpenModbus.Domain/Reading/Enums", documented);
    }

    private static IEnumerable<(string Path, string Source)> Files(string pattern)
    {
        var root = Path.Combine(Repository.Root, "src");
        var files = Repository.SourceFiles("src", pattern).ToList();
        Assert.NotEmpty(files);
        return files.Select(path => (Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/'), File.ReadAllText(path)));
    }
}
