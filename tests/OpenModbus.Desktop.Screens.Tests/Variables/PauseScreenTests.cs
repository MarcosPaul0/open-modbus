using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class PauseScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "LIVE-20 LIVE-21 a click pauses a variable, which keeps its value and time under Paused, and another click reads it again")]
    public async Task PausesOne()
    {
        using var run = await OpenAsync("Level");
        var time = run.TextOf("Level", "VariableTime");
        run.Click(run.InVariable<Button>("Level", "VariablePause"));
        Assert.Equal(("7", "Paused", time), (run.ValueOf("Level"), run.StateOf("Level"), run.TextOf("Level", "VariableTime")));
        var requests = run.Server.Requests.Count;
        run.Time.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(requests, run.Server.Requests.Count);

        var answer = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => answer.Task;
        run.Click(run.InVariable<Button>("Level", "VariablePause"));
        await run.Server.WaitForRequestsAsync(requests + 1, Token);
        Assert.Equal(("7", "Out of date"), (run.ValueOf("Level"), run.StateOf("Level")));
        answer.SetResult(new SimulatedReply.Raw(3, 2, 0, 9));
        await run.UntilValueAsync("Level", "9");
        Assert.Null(run.StateOf("Level"));
    }

    [AvaloniaFact(DisplayName = "LIVE-23 LIVE-24 Pause all becomes Resume all when nothing is read any more, and Pause all again when one variable is")]
    public async Task PausesAll()
    {
        using var run = await OpenAsync("Level", "Pump");
        Assert.Equal("Pause all", TextOfPauseAll(run));

        run.Pick("PauseAll");
        Assert.Equal(("Paused", "Paused", "Resume all"), (run.StateOf("Level"), run.StateOf("Pump"), TextOfPauseAll(run)));
        Assert.False(run.IsShown("VariablesSummary"));

        run.Click(run.InVariable<Button>("Pump", "VariablePause"));
        await run.UntilAsync(() => run.StateOf("Pump") is null);
        Assert.Equal(("Paused", "Pause all"), (run.StateOf("Level"), TextOfPauseAll(run)));

        run.Pick("PauseAll");
        run.Pick("PauseAll");
        await run.UntilAsync(() => run.StateOf("Level") is null && run.StateOf("Pump") is null);
        Assert.Equal("Pause all", TextOfPauseAll(run));
    }

    [AvaloniaFact(DisplayName = "LIVE-22 LIVE-28 without an observed variable there is nothing to pause, in the row or for all")]
    public async Task HasNothingToPause()
    {
        using var run = await OpenAsync("Level");
        run.Click(run.InVariable<Button>("Level", "VariablePause"));
        Assert.True(run.Find<Control>("PauseAll").IsEffectivelyEnabled);

        run.Click(run.InVariable<CheckBox>("Level", "VariableObserved"));
        await run.Variables.WhenIdleAsync();

        Assert.False(run.Find<Control>("PauseAll").IsEffectivelyEnabled);
        Assert.False(run.IsShown("VariablePause"));
        Assert.Equal((null, "Not observed"), (run.ValueOf("Level"), run.StateOf("Level")));
        run.Click(run.InVariable<CheckBox>("Level", "VariableObserved"));
        await run.UntilValueAsync("Level", "7");
        Assert.Null(run.StateOf("Level"));
    }

    [AvaloniaFact(DisplayName = "LIVE-32 while the connection is not open a paused value says Paused and the others say Out of date, each with its time")]
    public async Task TellsApart()
    {
        using var run = await OpenAsync("Level", "Pump");
        run.Click(run.InVariable<Button>("Level", "VariablePause"));
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());

        await run.Time.NextCycleAsync(Token);

        await run.UntilAsync(() => run.StateOf("Pump") == "Out of date");
        Assert.Equal("Paused", run.StateOf("Level"));
        Assert.All(["Level", "Pump"], name => Assert.NotNull(run.TextOf(name, "VariableTime")));
    }

    private static string? TextOfPauseAll(ScreenRun run)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return run.Find<Button>("PauseAll").Content as string;
    }

    /// <summary>Opens a connection whose variables are at the addresses 7, 8 and so on, and waits for their values.</summary>
    private static async Task<ScreenRun> OpenAsync(params string[] names)
    {
        var run = new ScreenRun();
        await run.ConnectAsync();
        run.ShowVariables();
        foreach (var (index, name) in names.Index())
        {
            await run.CreateVariableAsync(name, $"{7 + index}");
            await run.UntilValueAsync(name, $"{7 + index}");
        }

        return run;
    }
}
