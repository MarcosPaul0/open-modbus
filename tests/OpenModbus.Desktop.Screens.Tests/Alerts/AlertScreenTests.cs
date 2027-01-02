using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace OpenModbus.Desktop.Screens.Tests.Alerts;

public sealed class AlertScreenTests
{
    private const byte Coils = 1;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "ALERT-02 ALERT-14 ALERT-20 ALERT-60 ALERT-70 an alert on a coil triggers once in the list, and is there after reopening")]
    public async Task CreatesAlert()
    {
        using var folder = new TemporaryFolder();
        using (var run = await OpenAsync(folder))
        {
            run.OpenNewAlert("Pump on", variable: 0);
            await run.SaveAlertAsync();
            Assert.False(run.IsEditingAlert);
            Assert.Equal(["Alert saved"], run.TextsOf("AlertsMessage"));
            Assert.Equal(["Pump on"], run.AlertTexts("AlertName"));
            Assert.Equal(["Pump: changes to true"], run.AlertTexts("AlertConditions"));
            Assert.Empty(run.Events);

            run.Server.Set(Coils, 1, 1);
            await run.Time.NextCycleAsync(Token);
            await run.UntilAsync(() => run.Events.Count > 0);

            Assert.Equal(["Pump on"], run.Events);
            Assert.Equal(["Boiler"], run.TextsOf("EventConnection"));
            Assert.Equal(["Pump: changes to true · 1 · met"], run.TextsOf("EventDetail"));

            // It stays true in the next answer, which is no news.
            await run.Time.NextCycleAsync(Token);
            await run.Time.NextCycleAsync(Token);
            Assert.Equal(["Pump on"], run.Events);
        }

        using var again = new ScreenRun(folder: folder);
        Assert.Equal("Pump on", Assert.Single(Assert.Single(again.Stored).Alerts).Name.Value);
    }

    [AvaloniaFact(DisplayName = "ALERT-06 an edited alert starts with what is stored and keeps its identity")]
    public async Task Edits()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Pump on", variable: 1, comparison: 1);
        await run.SaveAlertAsync();
        var before = Assert.Single(run.Stored[0].Alerts);

        run.PickAlert("Edit", "Pump on");
        Assert.Equal("Pump on", run.Find<TextBox>("AlertEditName").Text);
        Assert.Equal((1, 1), (run.Find<ComboBox>("ConditionVariable").SelectedIndex, run.Find<ComboBox>("ConditionComparison").SelectedIndex));
        run.Type("AlertEditName", "Valve closed");
        await run.SaveAlertAsync();

        var after = Assert.Single(run.Stored[0].Alerts);
        Assert.Equal((before.Id, "Valve closed"), (after.Id, after.Name.Value));
        Assert.Equal(before.Groups, after.Groups);
        Assert.Equal(["Valve closed"], run.AlertTexts("AlertName"));
    }

    [AvaloniaFact(DisplayName = "ALERT-06 ALERT-61 a removed alert is asked about first, and its events stay in the list")]
    public async Task Removes()
    {
        using var run = await OpenAsync();
        run.Server.Set(Coils, 1, 1);
        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();
        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => run.Events.Count > 0);

        run.PickAlert("Remove", "Pump on");
        Assert.Equal(["Remove \"Pump on\"?", "This cannot be undone."], run.Question);
        await run.AnswerAsync("AnswerCancel");
        Assert.Single(run.Stored[0].Alerts);
        run.PickAlert("Remove", "Pump on");
        await run.AnswerAsync("AnswerConfirm");

        Assert.Empty(run.Stored[0].Alerts);
        Assert.Empty(run.AlertTexts("AlertName"));
        Assert.True(run.IsShown("NoAlert"));
        Assert.Equal(["Pump on"], run.Events);
    }

    [AvaloniaFact(DisplayName = "ALERT-07 removing a variable tells how many alerts go with it, and takes them only after the confirmation")]
    public async Task RemovesWithVariable()
    {
        using var run = await OpenAsync();
        foreach (var (name, variable) in new[] { ("A", 0), ("B", 0), ("C", 1) })
        {
            run.OpenNewAlert(name, variable);
            await run.SaveAlertAsync();
        }

        run.ShowVariables();
        run.PickVariable("Remove", "Pump");
        Assert.Equal(["Remove \"Pump\"?", "2 alerts that use it will be removed too. This cannot be undone."], run.Question);
        await run.AnswerAsync("AnswerCancel");
        Assert.Equal((2, 3), (run.Stored[0].Variables.Count, run.Stored[0].Alerts.Count));

        run.PickVariable("Remove", "Pump");
        await run.AnswerAsync("AnswerConfirm");
        Assert.Equal(["C"], run.Stored[0].Alerts.Select(alert => alert.Name.Value));
        run.ShowAlerts();
        Assert.Equal(["C"], run.AlertTexts("AlertName"));

        run.ShowVariables();
        run.PickVariable("Remove", "Valve");
        Assert.Equal("1 alert that uses it will be removed too. This cannot be undone.", run.Question[1]);
        await run.AnswerAsync("AnswerCancel");
    }

    [AvaloniaTheory(DisplayName = "ALERT-02 leaving the form of an alert asks only when something typed would be lost, also on exit")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AsksBeforeDiscarding(bool exits)
    {
        using var run = await OpenAsync();
        run.Pick("NewAlert");
        run.Pick("CancelAlert");
        Assert.False(run.IsEditingAlert);

        run.OpenNewAlert("Pump on", variable: 0);
        Leave();
        Assert.Equal(["Discard the changes?", "What you typed was not saved."], run.Question);
        await run.AnswerAsync("AnswerCancel");
        Assert.True(run.IsEditingAlert);
        Assert.True(run.Window.IsVisible);

        Leave();
        await run.AnswerAsync("AnswerConfirm");
        await run.UntilAsync(() => exits ? run.HasEnded : !run.IsEditingAlert);
        Assert.False(run.IsEditingAlert && run.Window.IsVisible);
        Assert.Empty(run.Stored[0].Alerts);

        void Leave()
        {
            if (exits)
            {
                run.Exit();
            }
            else
            {
                run.Pick("CancelAlert");
            }
        }
    }

    /// <summary>A connection with the coils Pump, at 1, and Valve, at 3, both off, on the screen of the alerts.</summary>
    private static async Task<ScreenRun> OpenAsync(TemporaryFolder? folder = null)
    {
        var run = new ScreenRun(folder: folder);
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        await run.StoreCoilAsync("Valve", 3);
        await run.LeaveAsync();
        run.Server.Set(Coils, 1, 0);
        run.Server.Set(Coils, 3, 0);
        await run.ConnectStoredAsync();
        await run.UntilValueAsync("Valve", "0");
        run.ShowAlerts();
        return run;
    }
}
