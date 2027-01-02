using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class DiscardVariableScreenTests
{
    [AvaloniaTheory(DisplayName = "VAR-16 Cancel, Escape and Exit ask about each kind of change, and Keep editing returns to it")]
    [InlineData("Cancel", "name")]
    [InlineData("Escape", "name")]
    [InlineData("Exit", "name")]
    [InlineData("Cancel", "area")]
    [InlineData("Cancel", "base")]
    [InlineData("Cancel", "observed")]
    [InlineData("Cancel", "description")]
    [InlineData("Cancel", "address")]
    public async Task Asks(string way, string changed)
    {
        using var run = await OpenEditAsync();
        Change(run, changed);

        Leave(run, way);
        Assert.Equal(["Discard the changes?", "What you typed was not saved."], run.Question);
        await run.AnswerAsync("AnswerCancel");
        Assert.True(run.IsEditingVariable);
        Assert.True(run.Window.IsVisible);

        Leave(run, way);
        await run.AnswerAsync("AnswerConfirm");
        await run.UntilAsync(() => way == "Exit" ? run.HasEnded : !run.IsEditingVariable);
        Assert.False(run.IsEditingVariable && run.Window.IsVisible);
        Assert.Equal("Level", Assert.Single(Assert.Single(run.Stored).Variables).Name.Value);
    }

    [AvaloniaTheory(DisplayName = "VAR-16 Cancel, Escape and Exit ask nothing when nothing changed, also after a value is typed back")]
    [InlineData("Cancel")]
    [InlineData("Escape")]
    [InlineData("Exit")]
    public async Task LeavesAtOnce(string way)
    {
        using var run = await OpenEditAsync();
        Change(run, "name");
        run.Type("VariableEditName", "Level");

        Leave(run, way);

        Assert.False(run.IsAsking);
        await run.UntilAsync(() => way == "Exit" ? run.HasEnded : !run.IsEditingVariable);
        Assert.False(run.IsEditingVariable && run.Window.IsVisible);
    }

    private static async Task<ScreenRun> OpenEditAsync()
    {
        var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        await run.CreateVariableAsync("Level", "7");
        run.PickVariable("Edit", "Level");
        return run;
    }

    private static void Change(ScreenRun run, string what)
    {
        switch (what)
        {
            case "area":
                run.Choose("VariableEditArea", 3);
                break;
            case "base":
                run.Choose("VariableEditBase", 1);
                break;
            case "observed":
                run.Click("VariableEditObserved");
                break;
            case "name":
                run.Type("VariableEditName", "Height");
                break;
            case "description":
                run.Type("VariableEditDescription", "Tank 2");
                break;
            default:
                run.Type("VariableEditAddress", "8");
                break;
        }
    }

    private static void Leave(ScreenRun run, string way)
    {
        switch (way)
        {
            case "Cancel":
                run.Click("CancelVariable");
                break;
            case "Escape":
                run.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                break;
            default:
                run.Exit();
                break;
        }

        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }
}
