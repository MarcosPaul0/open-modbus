using System.Globalization;
using static OpenModbus.PlatformPrototype.Tests.PrototypeRun;

namespace OpenModbus.PlatformPrototype.Tests;

public sealed class LanguageTests(PrototypeRun run)
{
    [Theory(DisplayName = "PLAT-15 a system in Portuguese shows every text in pt-BR")]
    [InlineData("pt-BR")]
    [InlineData("pt-PT")]
    public async Task Portuguese(string systemLanguage)
    {
        var window = await On(() => new MainWindow(Texts.For(CultureInfo.GetCultureInfo(systemLanguage)), run.App.Notifier, Clock));

        Assert.Equal("Enviar notificação", await On(() => window.SendButton.Content));
        await On(() => { window.ShowNotificationsAvailable(false); return Task.CompletedTask; });
        Assert.Equal("Notificações: indisponíveis", await On(() => window.NotificationStatus.Text));

        await Click(window.SendButton);
        Assert.Equal(("Pressão alta", "Pressão = 8,5 bar às 14:32:10"), await run.NextNotification());
    }

    [Theory(DisplayName = "PLAT-16 a system in another language shows every text in en-US")]
    [InlineData("en-GB")]
    [InlineData("de-DE")]
    public async Task OtherLanguages(string systemLanguage)
    {
        var window = await On(() => new MainWindow(Texts.For(CultureInfo.GetCultureInfo(systemLanguage)), run.App.Notifier, Clock));

        Assert.Equal("Send notification", await On(() => window.SendButton.Content));
        await On(() => { window.ShowNotificationsAvailable(false); return Task.CompletedTask; });
        Assert.Equal("Notifications: unavailable", await On(() => window.NotificationStatus.Text));

        await Click(window.SendButton);
        Assert.Equal(("High pressure", "Pressure = 8.5 bar at 14:32:10"), await run.NextNotification());
    }
}
