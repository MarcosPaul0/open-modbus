using Avalonia;
using Avalonia.Labs.Notifications;

namespace OpenModbus.Desktop.Shell;

/// <summary>What the library needs before the application starts.</summary>
internal static class NotificationSetup
{
    // Windows shows the name over each notification, and groups them by the other one.
    private const string Name = "OpenModbus";

    public static AppBuilder UseNotifications(this AppBuilder builder)
    {
        if (OperatingSystem.IsLinux())
        {
            return builder;
        }

        return builder.WithAppNotifications(OperatingSystem.IsWindows() ? new() { AppName = Name, AppUserModelId = Name } : new());
    }
}
