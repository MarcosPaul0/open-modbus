using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace OpenModbus.Desktop.Screens.Tests.Settings;

public sealed class SystemStartScreenTests
{
    [AvaloniaFact(DisplayName = "BACK-40 BACK-41 the start with the system is off until the user turns it on, and the same option turns it off")]
    public async Task TurnsOnAndOff()
    {
        using var run = new ScreenRun();
        run.OpenSettings();
        await run.Settings.WhenIdleAsync();
        Assert.False(IsChecked(run));
        Assert.Equal(0, run.SystemStart.Changes);

        await ToggleAsync(run);
        Assert.True(IsChecked(run));
        Assert.True(run.SystemStart.IsOn);

        await ToggleAsync(run);
        Assert.False(IsChecked(run));
        Assert.False(run.SystemStart.IsOn);
        Assert.Empty(run.TextsOf("Message"));
    }

    [AvaloniaTheory(DisplayName = "BACK-41 BACK-48 when the system refuses the change the user is told, and the option shows what is true")]
    [InlineData("en-US", false, "Could not turn on the start with the system: the system refused it")]
    [InlineData("en-US", true, "Could not turn off the start with the system: the system refused it")]
    [InlineData("pt-BR", false, "Não foi possível ativar o início com o sistema: o sistema recusou")]
    [InlineData("pt-BR", true, "Não foi possível desativar o início com o sistema: o sistema recusou")]
    public async Task TellsRefusal(string language, bool isOn, string message)
    {
        using var run = new ScreenRun(language);
        (run.SystemStart.IsOn, run.SystemStart.Refuses) = (isOn, true);
        run.OpenSettings();
        await run.Settings.WhenIdleAsync();

        await ToggleAsync(run);

        Assert.Equal(isOn, IsChecked(run));
        Assert.Equal([message], run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "BACK-41 what the user changed in the system itself shows at the next opening of the settings")]
    public async Task FollowsSystem()
    {
        using var run = new ScreenRun();
        run.OpenSettings();
        await run.LeaveSettingsAsync();
        run.SystemStart.IsOn = true;

        run.OpenSettings();
        await run.Settings.WhenIdleAsync();

        Assert.True(IsChecked(run));
    }

    private static bool? IsChecked(ScreenRun run)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return run.Find<CheckBox>("StartsWithSystem").IsChecked;
    }

    private static async Task ToggleAsync(ScreenRun run)
    {
        run.Click("StartsWithSystem");
        await run.Settings.WhenIdleAsync();
    }
}
