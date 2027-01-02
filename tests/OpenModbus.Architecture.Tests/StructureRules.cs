using System.Text.RegularExpressions;

namespace OpenModbus.Architecture.Tests;

/// <summary>
/// The kind folders of a context, a technology or a screen, and what each of them accepts. The rules
/// take the path and the text of a file, so the tests can run them over samples that break them.
/// </summary>
internal static partial class StructureRules
{
    private const string Enums = "Enums";
    private const string Ports = "Ports";
    private const string Components = "Components";

    private static readonly string[] _domain = ["Entities", "ValueObjects", Enums, "Services"];
    private static readonly string[] _application = ["UseCases", "Services", Ports, "Outcomes", "Models", Enums];
    private static readonly string[] _screen = ["ViewModels", "Models", Enums, Components];

    // A technology is divided by what it needs, so each one has its own folders.
    private static readonly Dictionary<string, string[]> _technologies = new()
    {
        ["Modbus"] = ["Adapters", "Protocol", "Transports", "Exceptions"],
        ["Persistence"] = ["Sqlite", "Json"],
        ["Logging"] = ["Adapters", "Format"],
        ["Notifications"] = ["Adapters"],
        ["Platform"] = ["Tray", "Instance", "Startup"],
    };

    // What the formats of a technology share stays beside their folders.
    private static readonly string[] _technologiesWithSharedFiles = ["Persistence"];

    /// <param name="path">Path below src, with forward slashes.</param>
    public static IEnumerable<string> FolderViolations(string path) =>
        AreaOf(path) is { } area && !IsInPlace(area) ? [path] : [];

    public static IEnumerable<string> EnumViolations(string path, string source)
    {
        if (AreaOf(path) is not { HasEnums: true } area)
        {
            return [];
        }

        return Types(source).Any(type => area.Kind == Enums ? !BelongsToEnums(type) : type.Keyword == "enum") ? [path] : [];
    }

    public static IEnumerable<string> PortViolations(string path, string source) =>
        AreaOf(path) is { Layer: "Application" } area && Types(source).Any(type => type.Keyword == "interface" != (area.Kind == Ports)) ? [path] : [];

    /// <summary>The namespace stops at the context, the technology or the screen.</summary>
    public static IEnumerable<string> NamespaceViolations(string path, string source) =>
        AreaOf(path) is { } area && area.Kind != Components && Namespace().Match(source).Groups["name"].Value != area.Namespace ? [path] : [];

    /// <summary>Every folder in the tree of a document, by its path from the root of the repository.</summary>
    public static IReadOnlySet<string> DocumentedFolders(string document)
    {
        HashSet<string> folders = [];
        List<string> parents = [];
        foreach (Match line in TreeFolder().Matches(document))
        {
            var depth = line.Groups["indent"].Length / 2;
            parents = [.. parents.Take(depth), line.Groups["name"].Value];
            folders.Add(string.Join('/', parents));
        }

        return folders;
    }

    /// <summary>The folder of a file as the document names it, or null when the file is in no kind folder.</summary>
    public static string? KindFolderOf(string path) => AreaOf(path) switch
    {
        null or { Kind: "" } => null,
        { Layer: "Desktop" } area => $"src/OpenModbus.Desktop/Screens/<Screen>/{area.Kind}",
        var area => $"src/OpenModbus.{area.Layer}/{area.Name}/{area.Kind}",
    };

    private static bool IsInPlace(Area area) => area.Layer switch
    {
        "Domain" => area.IsDirect && _domain.Contains(area.Kind),
        "Application" => area.IsDirect && _application.Contains(area.Kind),
        "Infrastructure" => area.IsDirect && (area.Kind.Length == 0
            ? _technologiesWithSharedFiles.Contains(area.Name)
            : _technologies.GetValueOrDefault(area.Name, []).Contains(area.Kind)),
        _ => area.Kind.Length == 0
            ? area.File.StartsWith($"{area.Name}View.", StringComparison.Ordinal)
            : _screen.Contains(area.Kind) && (area.IsDirect || area.Kind == Components),
    };

    private static bool BelongsToEnums(DeclaredType type) =>
        type.Keyword == "enum" || type.Name.EndsWith("Extensions", StringComparison.Ordinal);

    /// <summary>The place of a file, or null for one that is not in a context, a technology or a screen.</summary>
    private static Area? AreaOf(string path)
    {
        var parts = path.Split('/');
        var layer = parts[0]["OpenModbus.".Length..];
        var names = layer == "Desktop" ? 2 : 1;
        if (parts.Length < names + 2 || layer == "Desktop" && parts[1] != "Screens")
        {
            return null;
        }

        var kind = parts.Length > names + 2 ? parts[names + 1] : "";
        return new(layer, parts[names], kind, parts[^1], IsDirect: parts.Length <= names + 3, string.Join('.', parts.Take(names + 1)));
    }

    private static IEnumerable<DeclaredType> Types(string source) =>
        TypeDeclaration().Matches(source).Select(match => new DeclaredType(match.Groups["keyword"].Value, match.Groups["name"].Value));

    [GeneratedRegex(@"^(?:(?:public|internal|sealed|abstract|static|partial|readonly|file) )*(?<keyword>enum|interface|class|record|struct) (?:(?:class|struct) )?(?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex TypeDeclaration();

    [GeneratedRegex(@"^namespace (?<name>[\w.]+);", RegexOptions.Multiline)]
    private static partial Regex Namespace();

    [GeneratedRegex(@"^(?<indent>(?:  )*)(?<name>[\w.<>]+(?:/[\w.]+)*)/(?=\s|$)", RegexOptions.Multiline)]
    private static partial Regex TreeFolder();

    private sealed record DeclaredType(string Keyword, string Name);

    private sealed record Area(string Layer, string Name, string Kind, string File, bool IsDirect, string Namespace)
    {
        public bool HasEnums => Layer != "Infrastructure";
    }
}
