using Avalonia.Headless.XUnit;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Screens.Tests.Notifications;

public sealed class NotificationScreenTests
{
    private const byte Coils = 1;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "BACK-01 BACK-05 an alert sends one notification also while the window is on screen and in focus")]
    public async Task SendsWithWindowOpen()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        run.Server.Set(Coils, 1, 1);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        run.ShowAlerts();
        Assert.True(run.Window.IsActive);

        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();
        await run.UntilAsync(() => run.Alerts.Session.Rows.Count == 1);

        var shown = await run.Notifications.NextAsync(Token);
        Assert.Equal("Pump on", shown.Title);
        Assert.Matches(@"^.+ · Pump = .+ at \d\d:\d\d:\d\d$", shown.Body);
        Assert.False(run.Notifications.HasMore);
    }

    [AvaloniaTheory(DisplayName = "BACK-11 while the notifications fail the alerts say so, until one is sent")]
    [InlineData("en-US", "Notifications are not reaching you. What triggers still goes to the list below")]
    [InlineData("pt-BR", "As notificações não estão chegando até você. O que dispara continua indo para a lista abaixo")]
    public async Task TellsFailure(string language, string notice)
    {
        using var run = new ScreenRun(language);
        await run.ConnectAsync(timeout: "60000");
        run.ShowAlerts();
        Assert.False(run.IsShown("NotificationNotice"));

        run.Notifications.Failure = NotificationFailure.Unavailable;
        await run.SendNotificationAsync();
        Assert.Equal([notice], run.TextsOf("NotificationNoticeText"));

        run.Notifications.Failure = null;
        await run.SendNotificationAsync();
        Assert.False(run.IsShown("NotificationNotice"));
    }
}
