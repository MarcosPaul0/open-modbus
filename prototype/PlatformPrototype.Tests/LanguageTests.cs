using System.Globalization;
using Avalonia.Controls;
using static OpenModbus.PlatformPrototype.Tests.PrototypeRun;

namespace OpenModbus.PlatformPrototype.Tests;

public sealed class LanguageTests(PrototypeRun run)
{
    [Theory(DisplayName = "PLAT-15 a system in Portuguese shows every text in pt-BR")]
    [InlineData("pt-BR")]
    [InlineData("pt-PT")]
    public async Task Portuguese(string systemLanguage)
    {
        var texts = Texts.For(CultureInfo.GetCultureInfo(systemLanguage));
        var window = await On(() => new MainWindow(texts, run.App.Notifier, run.App.Tray, Clock));

        Assert.Equal("Enviar notificação", await On(() => window.SendButton.Content));
        await On(() => { window.ShowNotificationsAvailable(false); return Task.CompletedTask; });
        Assert.Equal("Notificações: indisponíveis", await On(() => window.NotificationStatus.Text));

        Assert.Equal("Sair", await On(() => window.ExitButton.Content));
        Assert.Equal(["Abrir", "Enviar notificação", "Sair"], await MenuOf(window, texts));
        Assert.Equal(["Bandeja: disponível", "Bandeja: indisponível"], await TrayStatusesOf(window));

        await Click(window.SendButton);
        Assert.Equal(("Pressão alta", "Pressão = 8,5 bar às 14:32:10"), await run.NextNotification());
    }

    [Theory(DisplayName = "PLAT-16 a system in another language shows every text in en-US")]
    [InlineData("en-GB")]
    [InlineData("de-DE")]
    public async Task OtherLanguages(string systemLanguage)
    {
        var texts = Texts.For(CultureInfo.GetCultureInfo(systemLanguage));
        var window = await On(() => new MainWindow(texts, run.App.Notifier, run.App.Tray, Clock));

        Assert.Equal("Send notification", await On(() => window.SendButton.Content));
        await On(() => { window.ShowNotificationsAvailable(false); return Task.CompletedTask; });
        Assert.Equal("Notifications: unavailable", await On(() => window.NotificationStatus.Text));

        Assert.Equal("Exit", await On(() => window.ExitButton.Content));
        Assert.Equal(["Open", "Send notification", "Exit"], await MenuOf(window, texts));
        Assert.Equal(["Tray: available", "Tray: unavailable"], await TrayStatusesOf(window));

        await Click(window.SendButton);
        Assert.Equal(("High pressure", "Pressure = 8.5 bar at 14:32:10"), await run.NextNotification());
    }

    private static Task<string[]> MenuOf(MainWindow window, Texts texts) =>
        On(() => App.CreateMenu(texts, window, () => { }).Items.Cast<NativeMenuItem>().Select(i => i.Header!).ToArray());

    private async Task<string[]> TrayStatusesOf(MainWindow window)
    {
        var available = await On(() => window.TrayStatus.Text);

        // A window that was never opened would be shown by the loss of the tray, so show it first.
        await On(() => { window.Show(); return Task.CompletedTask; });
        await run.Tray.DisappearAsync();
        await Until(window.TrayStatus, () => !run.App.Tray.IsAvailable);
        var unavailable = await On(() => window.TrayStatus.Text);
        await run.Tray.AppearAsync();
        await Until(window.TrayStatus, () => run.App.Tray.IsAvailable);
        return [available!, unavailable!];
    }
}
