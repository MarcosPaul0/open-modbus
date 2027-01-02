using Avalonia.Headless.XUnit;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Screens.Tests.Background;

public sealed class ExplanationScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaTheory(DisplayName = "BACK-21 BACK-48 the first time that the window is hidden a notification tells that it goes on in the tray and how to exit, and never again")]
    [InlineData("en-US", "OpenModbus is still running", "tray", "Exit")]
    [InlineData("pt-BR", "O OpenModbus continua em execução", "bandeja", "Sair")]
    public async Task ExplainsOnce(string language, string title, string place, string way)
    {
        using var folder = new TemporaryFolder();
        using (var run = new ScreenRun(language, folder))
        {
            run.CloseWindow();

            var told = await run.Notifications.NextAsync(Token);
            Assert.Equal((title, false), (told.Title, told.IsAlert));
            Assert.Contains(place, told.Body, StringComparison.Ordinal);
            Assert.Contains(way, told.Body, StringComparison.Ordinal);
            await run.UntilAsync(() => run.HasToldBackground);

            run.PickInTray(0);
            run.CloseWindow();
            await run.SendNotificationAsync();
            Assert.Equal("Pump on", (await run.Notifications.NextAsync(Token)).Title);
            run.Exit();
            await run.UntilEndedAsync();
        }

        using var next = new ScreenRun(language, folder);
        next.CloseWindow();
        await next.SendNotificationAsync();
        Assert.Equal("Pump on", (await next.Notifications.NextAsync(Token)).Title);
    }

    [AvaloniaFact(DisplayName = "BACK-21 when the system does not accept the notification it is sent the next time that the window is hidden")]
    public async Task TriesAgain()
    {
        using var run = new ScreenRun();
        run.Notifications.Failure = NotificationFailure.Unavailable;
        run.CloseWindow();
        await run.UntilAsync(() => run.IsMissingNotifications);
        Assert.False(run.HasToldBackground);

        run.Notifications.Failure = null;

        // The failure is known a moment before the first try ends, and while it runs there is no other.
        await run.UntilAsync(() =>
        {
            run.PickInTray(0);
            run.CloseWindow();
            return run.Notifications.HasMore;
        });

        Assert.Equal("OpenModbus is still running", (await run.Notifications.NextAsync(Token)).Title);
    }

    [AvaloniaFact(DisplayName = "BACK-21 without a tray the window is only minimized, and nothing is told")]
    public async Task TellsNothingWithoutTray()
    {
        using var run = new ScreenRun();
        run.Tray.IsAvailable = false;

        run.CloseWindow();

        await run.SendNotificationAsync();
        Assert.Equal("Pump on", (await run.Notifications.NextAsync(Token)).Title);
    }
}
