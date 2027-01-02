using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Screens.Tests.Notifications;

public sealed class NotificationClickScreenTests
{
    private const byte Coils = 1;
    private static readonly Notification _alert = new("Pump on", "", IsAlert: true);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaTheory(DisplayName = "BACK-07 a click on an alert shows the window on Alerts, in front, also when it was hidden or minimized")]
    [InlineData("hidden")]
    [InlineData("minimized")]
    [InlineData("on screen")]
    public async Task OpensAlerts(string window)
    {
        using var run = new ScreenRun();
        run.Tray.IsAvailable = window != "minimized";
        await run.ConnectAsync(timeout: "60000");
        if (window != "on screen")
        {
            run.CloseWindow();
        }

        await run.Notifications.ClickAsync(_alert);

        await run.UntilAsync(() => run.ShowsAlerts && run.Window.IsActive);
        Assert.Equal((true, WindowState.Normal), (run.Window.IsVisible, run.Window.WindowState));
    }

    [AvaloniaFact(DisplayName = "BACK-08 a click with a form or a question open shows the window as it was left")]
    public async Task KeepsForm()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        run.OpenNewVariable("Level", "7");
        await ClickHiddenAsync(run);
        Assert.Equal((true, false), (run.IsEditingVariable, run.ShowsAlerts));
        run.Click("CancelVariable");
        await run.AnswerAsync("AnswerConfirm");

        run.Click("Back");
        await ClickHiddenAsync(run);
        Assert.Equal((true, false), (run.IsAsking, run.ShowsAlerts));
    }

    [AvaloniaFact(DisplayName = "BACK-08 a click without a connection on screen, or on a notification that is not of an alert, shows the window as it was left")]
    public async Task KeepsScreen()
    {
        using var run = new ScreenRun();
        await ClickHiddenAsync(run);
        Assert.True(run.IsShown("NewConnection"));
        await run.ConnectAsync(timeout: "60000");

        await ClickHiddenAsync(run, _alert with { IsAlert = false });

        Assert.Equal((true, false), (run.ShowsReadings, run.ShowsAlerts));
    }

    [AvaloniaTheory(DisplayName = "BACK-14 what triggers behind a hidden or minimized window counts as not seen, also on Alerts, until the window shows it again")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CountsBehindWindow(bool hasTray)
    {
        using var run = new ScreenRun();
        run.Tray.IsAvailable = hasTray;
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        run.Server.Set(Coils, 1, 0);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        await run.UntilValueAsync("Pump", "0");
        run.ShowAlerts();
        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();

        run.CloseWindow();
        run.Server.Set(Coils, 1, 1);
        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => run.Alerts.Session.Unseen == "1");

        run.PickInTray(0);
        await run.UntilAsync(() => run.Alerts.Session.Unseen is null);
        Assert.Single(run.Triggered.Events);
    }

    private static async Task ClickHiddenAsync(ScreenRun run, Notification? notification = null)
    {
        run.CloseWindow();
        await run.Notifications.ClickAsync(notification ?? _alert);
        await run.UntilAsync(() => run.Window.IsVisible);
    }
}
