using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace OpenModbus.Desktop.Screens.Tests.Alerts;

public sealed class SessionScreenTests
{
    private const byte Coils = 1;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "ALERT-01 ALERT-64 Alerts is beside the other screens, explains itself while there is no alert and no event, and shows each alert with its conditions and state")]
    public async Task ShowsAlerts()
    {
        using var run = await OpenAsync();
        Assert.True(run.IsShown("ShowVariables") && run.IsShown("ShowReading") && run.IsShown("ShowAlerts"));
        run.ShowAlerts();
        Assert.True(run.IsShown("NoAlert") && run.IsShown("NoEvent"));
        Assert.False(run.Find<Control>("ClearSession").IsEffectivelyEnabled);

        run.Pick("FirstAlert");
        Assert.True(run.IsEditingAlert);
        run.Click("CancelAlert");
        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();

        Assert.False(run.IsShown("NoAlert"));
        Assert.Equal(["Pump on"], run.AlertTexts("AlertName"));
        Assert.Equal(["Pump: changes to true"], run.AlertTexts("AlertConditions"));
        Assert.Equal(["Normal"], run.AlertStates);
        Assert.Equal(["Loss and return"], run.CommunicationTexts("AlertConditions"));
    }

    [AvaloniaFact(DisplayName = "ALERT-66 ALERT-67 the tab counts what was notified while another screen was shown, for a screen reader too, and opening it takes the number away")]
    public async Task CountsUnseen()
    {
        using var run = await OpenAsync();
        await run.StoreAlertsAsync(60, run.Stored[0].Variables[0].Id);
        await ReopenAsync(run);
        Assert.False(run.IsShown("UnseenAlerts"));

        await SetAsync(run, true, events: 60);
        Assert.Equal(["60"], run.TextsOf("UnseenAlerts"));
        Assert.Equal("Alerts, 60 not seen", AutomationProperties.GetName(run.Find<RadioButton>("ShowAlerts")));
        await SetAsync(run, false, events: 60);
        Assert.Equal(["99+"], run.TextsOf("UnseenAlerts"));

        run.ShowAlerts();
        Assert.False(run.IsShown("UnseenAlerts"));
        Assert.Equal("Alerts", AutomationProperties.GetName(run.Find<RadioButton>("ShowAlerts")));
        await SetAsync(run, true, events: 60);
        run.ShowVariables();
        Assert.False(run.IsShown("UnseenAlerts"));
    }

    [AvaloniaFact(DisplayName = "ALERT-66 what triggers at the first answer counts as not seen, also when the connection was left from Alerts")]
    public async Task CountsAfterLeavingFromAlerts()
    {
        using var run = await OpenAsync();
        run.ShowAlerts();
        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();
        run.Server.Set(Coils, 1, 1);
        await ReopenAsync(run);
        await run.UntilAsync(() => run.Alerts.Session.Rows.Count == 1);

        Assert.Equal(["1"], run.TextsOf("UnseenAlerts"));
    }

    [AvaloniaFact(DisplayName = "ALERT-62 ALERT-63 the list shows the last 1000 events but draws only those in sight, and Clear empties it without another trigger")]
    public async Task ShowsLastAndClears()
    {
        using var run = await OpenAsync();
        await run.StoreAlertsAsync(400, run.Stored[0].Variables[0].Id);
        await ReopenAsync(run);
        run.ShowAlerts();
        await SetAsync(run, true, events: 400);
        await SetAsync(run, false, events: 400);
        await SetAsync(run, true, events: 400);
        Assert.Equal(1000, run.Alerts.Session.Rows.Select(row => row.Event).Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.InRange(run.All<TextBlock>("EventName").Count, 1, 50);

        run.Click("ClearSession");
        Assert.True(run.IsShown("NoEvent"));
        Assert.Empty(run.Events);
        await run.Time.NextCycleAsync(Token);
        await run.Time.NextCycleAsync(Token);
        Assert.Empty(run.Events);

        await SetAsync(run, false, events: 400);
        Assert.False(run.IsShown("NoEvent"));
    }

    [AvaloniaFact(DisplayName = "ALERT-64 ALERT-65 what triggers is written nowhere, and the list is empty after reopening")]
    public async Task WritesNothing()
    {
        using var folder = new TemporaryFolder();
        using (var first = await OpenAsync(folder))
        {
            await first.StoreAlertsAsync(1, first.Stored[0].Variables[0].Id);
            await ReopenAsync(first);
            var before = FilesIn(folder);
            await SetAsync(first, true, events: 1);
            first.ShowAlerts();
            Assert.Single(first.Events);
            Assert.Equal(before, FilesIn(folder));
        }

        using var run = new ScreenRun(folder: folder);
        await run.ConnectAsync(name: "Pump");
        run.ShowAlerts();
        Assert.True(run.IsShown("NoEvent"));
    }

    private static List<(string Name, string Content)> FilesIn(TemporaryFolder folder) =>
        [.. Directory.EnumerateFiles(folder.Path, "*", SearchOption.AllDirectories).Order().Select(file => (file, Convert.ToHexString(File.ReadAllBytes(file))))];

    /// <summary>Changes the coil, and waits until the list has one more event of each alert.</summary>
    private static async Task SetAsync(ScreenRun run, bool isOn, int events)
    {
        var rows = run.Alerts.Session.Rows;
        var before = rows.ToHashSet();
        run.Server.Set(Coils, 1, (ushort)(isOn ? 1 : 0));
        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => rows.Count >= events && !before.Contains(rows[events - 1]));
    }

    private static async Task ReopenAsync(ScreenRun run)
    {
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        await run.UntilAsync(() => run.ValueOf("Pump") is not null);
    }

    private static async Task<ScreenRun> OpenAsync(TemporaryFolder? folder = null)
    {
        var run = new ScreenRun(folder: folder);
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        run.Server.Set(Coils, 1, 0);
        await ReopenAsync(run);
        return run;
    }
}
