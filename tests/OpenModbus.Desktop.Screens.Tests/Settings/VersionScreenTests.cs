using System.Xml.Linq;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Tests.Settings;

public sealed class VersionScreenTests
{
    [AvaloniaFact(DisplayName = "REL-05 the settings show the version that the repository declares, in the language in use")]
    public void ShowsVersion()
    {
        var declared = DeclaredVersion();
        using var run = new ScreenRun("en-US");
        run.OpenSettings();
        Assert.Equal([$"Version {declared}"], run.TextsOf("Version"));

        run.Settings.SelectedLanguage = run.Settings.Languages.Single(option => option.Name.StartsWith("Português", StringComparison.Ordinal));

        Assert.Equal([$"Versão {declared}"], run.TextsOf("Version"));
    }

    private static string DeclaredVersion()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "OpenModbus.slnx")))
        {
            folder = folder.Parent!;
        }

        return XDocument.Load(Path.Combine(folder.FullName, "Directory.Build.props")).Descendants("Version").Single().Value;
    }
}
