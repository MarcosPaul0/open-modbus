using Avalonia.Headless.XUnit;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class ReadingTimeScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // The device answers while the clock stands still, so the time of a value is exact.
    [AvaloniaFact(DisplayName = "LIVE-30 LIVE-34 a good value shows the local time of its answer, from 00 to 23, and no word about its quality")]
    public async Task ShowsTime()
    {
        using var run = await OpenAsync(new(2026, 12, 30, 14, 32, 4, TimeSpan.Zero), hoursFromUtc: 3);

        Assert.Equal(("7", null, "17:32:04"), Shown(run));
        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => Shown(run) == ("7", null, "17:32:05"));
    }

    [AvaloniaTheory(DisplayName = "LIVE-31 LIVE-32 when midnight passes with no new reading, the old value shows its date in the format of the language")]
    [InlineData("pt-BR", "30/12/2026 23:59:30", "Desatualizado")]
    [InlineData("en-US", "12/30/2026 23:59:30", "Out of date")]
    public async Task ShowsDate(string language, string expected, string state)
    {
        using var run = await OpenAsync(new(2026, 12, 30, 23, 59, 29, TimeSpan.Zero), hoursFromUtc: 0, language);
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());
        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => Shown(run).Time == "23:59:30");
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());
        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => Shown(run).State == state);
        Assert.Equal(("7", state, "23:59:30"), Shown(run));

        // Nothing answers any more, so only the change of the day can refresh the row.
        run.Server.Dispose();
        run.Time.Advance(TimeSpan.FromMinutes(1));

        await run.UntilAsync(() => Shown(run).Time == expected);
        Assert.Equal(("7", state, expected), Shown(run));
    }

    [AvaloniaFact(DisplayName = "LIVE-33 a refused variable shows the exception in place of the value, and the time of the last valid one below")]
    public async Task ShowsTimeOfLastValue()
    {
        using var run = await OpenAsync(new(2026, 12, 30, 14, 32, 5, TimeSpan.Zero), hoursFromUtc: 0);
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.DeviceException(2));

        await run.Time.NextCycleAsync(Token);

        await run.UntilAsync(() => Shown(run) == (null, "Exception 02: Illegal data address", "Last value at 14:32:05"));
    }

    [AvaloniaFact(DisplayName = "LIVE-33 LIVE-35 a variable that never gave a value, or that reads something else now, shows no time")]
    public async Task ShowsNoTime()
    {
        using var run = await OpenAsync(new(2026, 12, 30, 14, 32, 5, TimeSpan.Zero), hoursFromUtc: 0);
        run.PickVariable("Edit", "Level");
        run.Type("VariableEditAddress", "9000");
        await run.SaveVariableAsync();

        await run.UntilAsync(() => Shown(run) == (null, "Exception 02: Illegal data address", null));
    }

    [AvaloniaFact(DisplayName = "LIVE-35 a variable that is not observed any more shows no time")]
    public async Task ForgetsTime()
    {
        using var run = await OpenAsync(new(2026, 12, 30, 14, 32, 5, TimeSpan.Zero), hoursFromUtc: 0);

        run.Click(run.InVariable<Avalonia.Controls.CheckBox>("Level", "VariableObserved"));
        await run.Variables.WhenIdleAsync();

        Assert.Equal((null, "Not observed", null), Shown(run));
    }

    private static (string? Value, string? State, string? Time) Shown(ScreenRun run) =>
        (run.ValueOf("Level"), run.StateOf("Level"), run.TextOf("Level", "VariableTime"));

    private static async Task<ScreenRun> OpenAsync(DateTimeOffset now, int hoursFromUtc, string language = "en-US")
    {
        var run = new ScreenRun(language);
        run.Time.SetUtcNow(now);
        run.Time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(hoursFromUtc), "test", "test"));
        await run.ConnectAsync();
        run.ShowVariables();
        await run.CreateVariableAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        return run;
    }
}
