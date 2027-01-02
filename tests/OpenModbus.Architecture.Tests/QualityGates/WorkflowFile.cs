using YamlDotNet.RepresentationModel;

namespace OpenModbus.Architecture.Tests.QualityGates;

/// <summary>Reads what a workflow of GitHub Actions says.</summary>
internal static class WorkflowFile
{
    public static YamlMappingNode Map(YamlMappingNode node, string key) => (YamlMappingNode)node.Children[key];

    public static string Text(YamlMappingNode node, string key) => ((YamlScalarNode)node.Children[key]).Value!;

    public static IEnumerable<string> Values(YamlMappingNode node, string key) =>
        ((YamlSequenceNode)node.Children[key]).Children.Select(value => ((YamlScalarNode)value).Value!);

    public static IEnumerable<string> Keys(YamlMappingNode node) => node.Children.Keys.Select(key => ((YamlScalarNode)key).Value!);

    public static YamlMappingNode Parse(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        return (YamlMappingNode)stream.Documents[0].RootNode;
    }

    public static string Read(string path) => File.ReadAllText(Path.Combine(Repository.Root, path));
}
