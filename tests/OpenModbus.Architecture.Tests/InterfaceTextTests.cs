using System.Text.RegularExpressions;

namespace OpenModbus.Architecture.Tests;

/// <summary>A text written in XAML would stay in one language.</summary>
public sealed partial class InterfaceTextTests
{
    [Fact(DisplayName = "TCP-33 no XAML file holds a literal text")]
    public void XamlHasNoLiteralText()
    {
        var files = Repository.SourceFiles("src", "*.axaml").ToList();

        Assert.NotEmpty(files);
        Violations.AssertNone(files.SelectMany(path =>
            LiteralTexts(File.ReadAllText(path)).Select(text => $"{Path.GetRelativePath(Repository.Root, path)}: {text}")));
    }

    [Theory(DisplayName = "TCP-33 a literal text in XAML is named")]
    [InlineData("""<TextBlock Text="Read" />""", "Text=\"Read\"")]
    [InlineData("""<Button Content="Read" />""", "Content=\"Read\"")]
    [InlineData("""<ui:Field Label="Host" />""", "Label=\"Host\"")]
    [InlineData("""<TextBox PlaceholderText="Host" />""", "PlaceholderText=\"Host\"")]
    [InlineData("""<Border ToolTip.Tip="Help" />""", "ToolTip.Tip=\"Help\"")]
    [InlineData("""<Button>Read</Button>""", ">Read<")]
    public void LiteralTextIsNamed(string xaml, string named) => Assert.Equal([named], LiteralTexts(xaml));

    [Theory(DisplayName = "TCP-33 a bound text and other attributes are accepted")]
    [InlineData("""<TextBlock Name="Read" Text="{Binding Texts.Read}" />""")]
    [InlineData("""<Button Content="{Binding Texts.Read}">  </Button>""")]
    public void BoundTextIsAccepted(string xaml) => Assert.Empty(LiteralTexts(xaml));

    private static IEnumerable<string> LiteralTexts(string xaml) =>
        LiteralText().Matches(Comment().Replace(xaml, "")).Select(match => match.Value.Trim());

    [GeneratedRegex("""(?<=\s)(Text|Content|Header|Label|Title|Hint|Error|Watermark|PlaceholderText|ToolTip\.Tip|AutomationProperties\.Name)="[^"{]+"|>\s*[^<>\s][^<>]*<""")]
    private static partial Regex LiteralText();

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
