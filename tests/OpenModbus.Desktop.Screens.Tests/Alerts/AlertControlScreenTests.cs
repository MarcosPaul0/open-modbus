using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Tests.Alerts;

public sealed class AlertControlScreenTests
{
    private const byte Coils = 1;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "ALERT-50 ALERT-51 ALERT-58 the state of an alert and the bell of its variable follow the values, and a disabled alert dims the bell")]
    public async Task ShowsStateAndBell()
    {
        using var run = await OpenAsync();
        run.ShowVariables();
        Assert.False(run.IsShown("VariableBell"));

        run.ShowAlerts();
        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();
        Assert.Equal(["Normal"], run.AlertStates);
        run.OpenNewAlert("Pump on too", variable: 0);
        await run.SaveAlertAsync();
        run.PickAlert("Toggle", "Pump on too");
        await run.SettleAsync();
        Assert.Equal(["Normal", "Disabled"], run.AlertStates);
        Assert.Equal([true, false], run.Stored[0].Alerts.Select(alert => alert.IsEnabled));
        run.ShowVariables();
        AssertBell("In alerts: Pump on, Pump on too");

        await SetAsync(run, true);
        await run.UntilAsync(() => Bell().Classes.Contains("active"));
        AssertBell("In alerts: Pump on, Pump on too. Active: Pump on", "active");
        Assert.Single(run.All<Hint>("VariableBell"));
        run.ShowAlerts();
        Assert.Equal(["Active", "Disabled"], run.AlertStates);

        run.PickAlert("Toggle", "Pump on");
        await run.SettleAsync();
        Assert.Equal(["Disabled", "Disabled"], run.AlertStates);
        run.ShowVariables();
        AssertBell("In alerts: Pump on, Pump on too", "dimmed");

        // Enabled again, it starts over with the value that is still there.
        run.ShowAlerts();
        run.PickAlert("Toggle", "Pump on");
        await run.SettleAsync();
        Assert.Equal((2, "Active"), (run.Events.Count, run.AlertStates[0]));

        PathIcon Bell() => run.InVariable<PathIcon>("Pump", "Bell");

        void AssertBell(string text, string? look = null)
        {
            var hint = run.InVariable<Hint>("Pump", "VariableBell");
            Assert.True(hint.IsVisible);
            Assert.Equal((text, text), (ToolTip.GetTip(hint), AutomationProperties.GetName(hint)));
            Assert.Equal((look == "active", look == "dimmed"), (Bell().Classes.Contains("active"), Bell().Classes.Contains("dimmed")));
        }
    }

    [AvaloniaFact(DisplayName = "ALERT-50 the names of the alerts appear when the keyboard reaches the bell, and go away with it")]
    public async Task OpensBellWithKeyboard()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();
        run.ShowVariables();
        var bell = run.InVariable<Hint>("Pump", "VariableBell");

        run.InVariable<CheckBox>("Pump", "VariableObserved").Focus();
        run.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        Assert.True(bell.IsFocused);
        Assert.True(ToolTip.GetIsOpen(bell));

        run.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        Assert.False(ToolTip.GetIsOpen(bell));
    }

    [AvaloniaFact(DisplayName = "ALERT-52 ALERT-53 an alert tells which variable is not observed or paused, and Observe observes all of them")]
    public async Task ObservesVariables()
    {
        using var run = await OpenAsync();
        run.OpenNewAlert("Both", variable: 0);
        run.Pick("AddCondition");
        run.Choose("ConditionVariable", 1, 1);
        await run.SaveAlertAsync();
        Assert.False(run.IsShown("AlertUnavailable"));

        run.ShowVariables();
        run.InVariable<CheckBox>("Pump", "VariableObserved").IsChecked = false;
        run.InVariable<CheckBox>("Valve", "VariableObserved").IsChecked = false;
        await run.SettleAsync();
        run.ShowAlerts();
        Assert.Equal(["Pump: not observed; Valve: not observed"], run.AlertTexts("AlertUnavailable"));

        run.Click(Assert.Single(run.All<Control>("ObserveAll")));
        await run.SettleAsync();
        await run.UntilAsync(() => !run.IsShown("AlertUnavailable"));
        Assert.All(run.Stored[0].Variables, variable => Assert.True(variable.IsObserved));

        run.ShowVariables();
        Assert.True(run.InVariable<CheckBox>("Pump", "VariableObserved").IsChecked);
        run.Click(run.InVariable<Components.Ui.Button>("Pump", "VariablePause"));
        run.ShowAlerts();
        Assert.Equal(["Pump: paused"], run.AlertTexts("AlertUnavailable"));
        Assert.False(run.IsShown("ObserveAll"));
    }

    [AvaloniaFact(DisplayName = "ALERT-54 ALERT-55 ALERT-56 a silenced alert shows until when, also after reopening, lists its events as silenced, and stops at its end by itself")]
    public async Task Silences()
    {
        using var folder = new TemporaryFolder();
        using (var first = await OpenAsync(folder))
        {
            first.OpenNewAlert("Pump on", variable: 0);
            await first.SaveAlertAsync();
            Assert.DoesNotContain("EndSilence", first.ActionsOf(first.AlertMenu("Pump on")));
            first.PickAlert("Silence/OneHour", "Pump on");
            await first.SettleAsync();
            Assert.Equal(["Silenced until 01/01/2000 01:00:00"], first.AlertTexts("AlertSilence"));

            await SetAsync(first, true);
            await first.UntilAsync(() => first.Events.Count == 1);
            Assert.Equal(["Silenced"], first.TextsOf("EventDelivery"));
        }

        using var run = new ScreenRun(folder: folder);
        Assert.Equal(TimeSpan.FromHours(1), run.Stored[0].Alerts[0].SilencedUntil - new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [AvaloniaFact(DisplayName = "ALERT-54 ALERT-55 the communication alert is silenced too, and End silence or the end of its time take the notice away")]
    public async Task SilencesCommunication()
    {
        using var run = await OpenAsync();
        run.PickCommunication("Silence/FifteenMinutes");
        await run.SettleAsync();
        Assert.Equal(["Silenced until 01/01/2000 00:15:00"], run.CommunicationTexts("AlertSilence"));

        run.PickCommunication("EndSilence");
        await run.SettleAsync();
        Assert.Empty(run.CommunicationTexts("AlertSilence"));
        Assert.Null(run.Stored[0].Communication.SilencedUntil);

        run.PickCommunication("Silence/FifteenMinutes");
        await run.SettleAsync();
        run.Time.Advance(TimeSpan.FromMinutes(15));
        await run.UntilAsync(() => run.CommunicationTexts("AlertSilence").Count == 0);
        Assert.Empty(run.Events);
    }

    [AvaloniaFact(DisplayName = "ALERT-56 a silence that ends in months, because the clock was set back, is shown and still ends by itself")]
    public async Task EndsFarSilence()
    {
        using var folder = new TemporaryFolder();

        // Open until the end, because its server is the one of the connection.
        using var first = await OpenAsync(folder);
        await first.LeaveAsync();
        first.Time.Advance(TimeSpan.FromDays(60));
        await first.ConnectStoredAsync();
        first.ShowAlerts();
        first.PickCommunication("Silence/OneHour");
        await first.SettleAsync();

        using var run = new ScreenRun(folder: folder);
        await run.ConnectStoredAsync();
        run.ShowAlerts();
        Assert.Single(run.CommunicationTexts("AlertSilence"));

        foreach (var _ in Enumerable.Range(0, 61))
        {
            run.Time.Advance(TimeSpan.FromDays(1));
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }

        await run.UntilAsync(() => run.CommunicationTexts("AlertSilence").Count == 0);
    }

    [AvaloniaFact(DisplayName = "ALERT-76 a silence that cannot be stored says why, and the alert stays as it was")]
    public async Task TellsFailure()
    {
        using var folder = new TemporaryFolder();
        using var run = await OpenAsync(folder);
        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();
        File.Delete(Path.Combine(folder.Path, "openmodbus.db"));

        foreach (var action in new[] { "Silence/OneHour", "Toggle" })
        {
            run.PickAlert(action, "Pump on");
            await run.SettleAsync();
            Assert.StartsWith("Not saved.", Assert.Single(run.TextsOf("AlertsMessage")));
        }

        Assert.Empty(run.AlertTexts("AlertSilence"));
        Assert.Equal(["Normal"], run.AlertStates);
    }

    private static async Task SetAsync(ScreenRun run, bool isOn)
    {
        run.Server.Set(Coils, 1, (ushort)(isOn ? 1 : 0));
        await run.Time.NextCycleAsync(Token);
    }

    /// <summary>A connection with two coils that are off, and were read, on the screen of the alerts.</summary>
    private static async Task<ScreenRun> OpenAsync(TemporaryFolder? folder = null)
    {
        var run = new ScreenRun(folder: folder);
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        await run.StoreCoilAsync("Valve", 3);
        run.Server.Set(Coils, 1, 0, 0, 0);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        await run.UntilAsync(() => run.ValueOf("Pump") is not null && run.ValueOf("Valve") is not null);
        run.ShowAlerts();
        return run;
    }
}
