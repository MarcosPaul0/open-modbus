using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ProfileScreenTests
{
    [AvaloniaFact(DisplayName = "PROF-07 PROF-25 without a configuration the application tells that no profile was saved and shows a new one, with no warning")]
    public void OpensForTheFirstTime()
    {
        using var run = new ScreenRun();

        Assert.Equal("No profile was saved yet", run.Find<ComboBox>("Profile").PlaceholderText);
        Assert.Contains("No profile was saved yet", run.TextsIn("Profile"));
        Assert.Equal(1, run.Find<ComboBox>("Profile").GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PlaceholderTextBlock").Opacity);
        Assert.Null(run.SelectedProfile);
        Assert.Equal(["", "", "502", "1", "1000"], run.Form);
        Assert.Empty(run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "PROF-02 a saved profile is selected in the list and the user is told that it was saved")]
    public async Task Saves()
    {
        using var run = new ScreenRun();
        run.Describe("Boiler");

        await run.SaveAsync();

        Assert.Equal(["Boiler"], run.Profiles);
        Assert.Equal("Boiler", run.SelectedProfile);
        Assert.Equal(["Profile saved"], run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "PROF-02 saving again changes the same profile, also when only the case of its name changed")]
    public async Task SavesAgain()
    {
        using var run = new ScreenRun();
        run.Describe("boiler");
        await run.SaveAsync();

        run.Type("ProfileName", "Boiler");
        run.Type("Unit", "7");
        await run.SaveAsync();

        Assert.Equal(["Boiler"], run.Profiles);
        Assert.Equal("Boiler", run.SelectedProfile);
        Assert.Contains("Boiler", run.TextsIn("Profile"));
        Assert.Equal("7", run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-01 PROF-20 reopening the application shows the last selected profile, disconnected, and contacts no server")]
    public async Task Restores()
    {
        using var folder = new TemporaryFolder();
        string port;
        using var server = SimulatedServer.Start();
        using (var run = new ScreenRun(folder: folder))
        {
            run.Describe("Boiler");
            run.Type("Port", port = $"{server.Port}");
            run.Type("Unit", "17");
            run.Type("Timeout", "2500");
            await run.SaveAsync();
        }

        using var again = new ScreenRun(folder: folder);

        Assert.Equal(["Boiler"], again.Profiles);
        Assert.Equal("Boiler", again.SelectedProfile);
        Assert.Equal(["Boiler", SimulatedServer.Host, port, "17", "2500"], again.Form);
        Assert.Equal("Disconnected", again.Find<Badge>("ConnectionState").Text);
        Assert.Equal(0, server.AcceptedConnections);
    }
}
