using Avalonia.Headless.XUnit;
using OpenModbus.Application.Configuration;

namespace OpenModbus.Desktop.Screens.Tests.Background;

public sealed class TrayScreenTests
{
    [AvaloniaFact(DisplayName = "BACK-26 the icon is there while there is a tray, with its three items in the language of the application")]
    public void ShowsIcon()
    {
        using var run = new ScreenRun();
        Assert.Equal((true, "OpenModbus"), (run.TrayIcon.IsVisible, run.TrayIcon.ToolTipText));
        Assert.Equal(["Open", "Pause all", "Exit"], Texts(run));

        run.ChangeLanguage(Language.BrazilianPortuguese);
        Assert.Equal(["Abrir", "Pausar todas", "Sair"], Texts(run));

        run.Tray.IsAvailable = false;
        run.IsShown("NewConnection");
        Assert.False(run.TrayIcon.IsVisible);
        run.Tray.IsAvailable = true;
        run.IsShown("NewConnection");
        Assert.True(run.TrayIcon.IsVisible);
    }

    [AvaloniaFact(DisplayName = "BACK-28 the tray pauses and resumes everything as the screen does, whichever of them was used before")]
    public async Task PausesAll()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        await run.CreateVariableAsync("Level", "7");
        await run.CreateVariableAsync("Flow", "8");
        run.CloseWindow();

        run.PickInTray(1);
        Assert.Equal("Resume all", Texts(run)[1]);
        run.PickInTray(0);
        Assert.Equal(("Paused", "Paused"), (run.StateOf("Level"), run.StateOf("Flow")));

        run.Click("PauseAll");
        await run.UntilAsync(() => Texts(run)[1] == "Pause all");
        run.Click("PauseAll");
        await run.UntilAsync(() => Texts(run)[1] == "Resume all");
        run.PickInTray(1);
        Assert.Equal("Pause all", Texts(run)[1]);
        Assert.NotEqual("Paused", run.StateOf("Level"));
    }

    [AvaloniaFact(DisplayName = "BACK-29 Pause all is disabled without a connection on screen, or without an observed variable")]
    public async Task DisablesPause()
    {
        using var run = new ScreenRun();
        Assert.False(run.TrayItems[1].IsEnabled);
        await run.ConnectAsync(timeout: "60000");
        Assert.False(run.TrayItems[1].IsEnabled);
        run.ShowVariables();
        await run.CreateVariableAsync("Level", "7");
        await run.UntilAsync(() => run.TrayItems[1].IsEnabled);
        run.PickInTray(1);

        await run.LeaveAsync();
        Assert.Equal((false, "Pause all"), (run.TrayItems[1].IsEnabled, Texts(run)[1]));
    }

    private static List<string?> Texts(ScreenRun run) => [.. run.TrayItems.Select(item => item.Header)];
}
