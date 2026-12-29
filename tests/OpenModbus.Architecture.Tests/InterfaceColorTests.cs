using System.Text.RegularExpressions;

namespace OpenModbus.Architecture.Tests;

/// <summary>A color written outside the tokens would not follow the light and the dark theme.</summary>
public sealed partial class InterfaceColorTests
{
    [Fact(DisplayName = "every color of the interface comes from Tokens.axaml")]
    public void ColorsComeFromTokens()
    {
        var files = Repository.SourceFiles("src", "*.axaml").Where(path => Path.GetFileName(path) != "Tokens.axaml").ToList();

        Assert.NotEmpty(files);
        Violations.AssertNone(files.SelectMany(path =>
            LiteralColors(File.ReadAllText(path)).Select(color => $"{Path.GetRelativePath(Repository.Root, path)}: {color}")));
    }

    [Theory(DisplayName = "a color outside the tokens is named")]
    [InlineData("""<Border Background="#0052ff" />""", "Background=\"#0052ff\"")]
    [InlineData("""<TextBlock Foreground="White" />""", "Foreground=\"White\"")]
    [InlineData("""<Setter Property="BorderBrush" Value="Red" />""", "Property=\"BorderBrush\" Value=\"Red\"")]
    [InlineData("""<Setter Property="Background" Value="{DynamicResource SystemAccentColor}" />""", "{DynamicResource SystemAccentColor}")]
    public void LiteralColorIsNamed(string xaml, string named) => Assert.Equal([named], LiteralColors(xaml));

    [Theory(DisplayName = "a token, a template binding and a transparent brush are accepted")]
    [InlineData("""<Setter Property="Background" Value="{DynamicResource CanvasBrush}" />""")]
    [InlineData("""<Border Background="{TemplateBinding Background}" />""")]
    [InlineData("""<Setter Property="Background" Value="Transparent" />""")]
    public void TokenIsAccepted(string xaml) => Assert.Empty(LiteralColors(xaml));

    private static IEnumerable<string> LiteralColors(string xaml) => LiteralColor().Matches(xaml).Select(match => match.Value);

    [GeneratedRegex("""(Property="[\w.]*(Background|Foreground|Brush|Fill|Stroke)"\s+Value|(?<=[\s.])(Background|Foreground|\w*Brush|Fill|Stroke|Color))="(?!Transparent")[^"{]+"|\{\w+Resource System\w+\}""")]
    private static partial Regex LiteralColor();
}
