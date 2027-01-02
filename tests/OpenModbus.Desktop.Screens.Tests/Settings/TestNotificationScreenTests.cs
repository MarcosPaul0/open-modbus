using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Screens.Tests.Settings;

public sealed class TestNotificationScreenTests
{
    [AvaloniaTheory(DisplayName = "BACK-13 Send test notification sends one and tells that the system accepted it, in the language in use")]
    [InlineData("en-US", "Send test notification", "Test notification", "The system accepted the notification. If it did not appear, look at the notification settings of the system")]
    [InlineData("pt-BR", "Enviar notificação de teste", "Notificação de teste", "O sistema aceitou a notificação. Se ela não apareceu, veja as configurações de notificação do sistema")]
    public async Task SendsOne(string language, string button, string title, string message)
    {
        using var run = new ScreenRun(language);
        run.OpenSettings();
        Assert.Equal(button, run.Find<Button>("SendTestNotification").Content);

        await SendAsync(run);

        var shown = await run.Notifications.NextAsync(TestContext.Current.CancellationToken);
        Assert.Equal((title, false), (shown.Title, shown.IsAlert));
        Assert.False(run.Notifications.HasMore);
        Assert.Equal([message], run.TextsOf("Message"));
        Assert.True(run.Settings.Message.IsSuccess);
    }

    [AvaloniaTheory(DisplayName = "BACK-13 a test that fails tells its reason, in the language in use")]
    [InlineData("en-US", NotificationFailure.Unavailable, "The notification was not sent: this system has no notification service now")]
    [InlineData("en-US", NotificationFailure.Refused, "The notification was not sent: the system refused it")]
    [InlineData("en-US", NotificationFailure.NoAnswer, "The notification was not sent: the system did not answer in time")]
    [InlineData("pt-BR", NotificationFailure.Unavailable, "A notificação não foi enviada: este sistema está sem serviço de notificações")]
    [InlineData("pt-BR", NotificationFailure.Refused, "A notificação não foi enviada: o sistema a recusou")]
    [InlineData("pt-BR", NotificationFailure.NoAnswer, "A notificação não foi enviada: o sistema não respondeu a tempo")]
    public async Task TellsReason(string language, NotificationFailure failure, string message)
    {
        using var run = new ScreenRun(language);
        run.Notifications.Failure = failure;
        run.OpenSettings();

        await SendAsync(run);

        Assert.Equal([message], run.TextsOf("Message"));
        Assert.False(run.Settings.Message.IsSuccess);
    }

    private static async Task SendAsync(ScreenRun run)
    {
        run.Click("SendTestNotification");
        await (run.Settings.SendTestNotificationCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not send a notification."));
    }
}
