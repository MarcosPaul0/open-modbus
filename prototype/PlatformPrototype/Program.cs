using System.Globalization;
using Avalonia;
using Avalonia.Labs.Notifications;

namespace OpenModbus.PlatformPrototype;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args) =>
        CreateAppBuilder(Texts.For(CultureInfo.CurrentUICulture), TimeProvider.System)
            .UsePlatformDetect()
            .StartWithClassicDesktopLifetime(args);

    internal static AppBuilder CreateAppBuilder(Texts texts, TimeProvider time)
    {
        var options = OperatingSystem.IsWindows()
            ? new AppNotificationOptions { AppName = "OpenModbus prototype", AppUserModelId = "OpenModbus.PlatformPrototype" }
            : new AppNotificationOptions();

        return AppBuilder.Configure(() => new App(texts, time)).LogToTrace().WithAppNotifications(options);
    }
}
