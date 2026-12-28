using System.Runtime.InteropServices;
using Avalonia.Labs.Notifications;
using Tmds.DBus.Protocol;

namespace OpenModbus.PlatformPrototype;

/// <summary>Sends through the operating system and says whether that is possible.</summary>
internal sealed class NativeNotifier
{
    private const string Portal = "org.freedesktop.portal.Desktop";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    public async Task<bool> IsAvailableAsync() =>
        OperatingSystem.IsLinux() ? await PortalAnswersAsync() : NativeNotificationManager.Current is not null;

    /// <returns>False when the service is unavailable.</returns>
    public async Task<bool> SendAsync(string title, string body)
    {
        if (!await IsAvailableAsync() || NativeNotificationManager.Current?.CreateNotification(null) is not { } notification)
        {
            return false;
        }

        notification.Title = title;
        notification.Message = body;
        try
        {
            notification.Show();
            return true;
        }
        catch (COMException)
        {
            return false;
        }
    }

    // The library checks the portal once, at startup, and does not expose the answer.
    private static async Task<bool> PortalAnswersAsync()
    {
        try
        {
            var bus = DBusConnection.Session;
            await bus.CallMethodAsync(CreateVersionRequest(bus)).WaitAsync(_timeout);
            return true;
        }
        catch (Exception e) when (e is DBusExceptionBase or TimeoutException)
        {
            return false;
        }
    }

    private static MessageBuffer CreateVersionRequest(DBusConnection bus)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Portal, "/org/freedesktop/portal/desktop", "org.freedesktop.DBus.Properties", "Get", "ss");
        writer.WriteString("org.freedesktop.portal.Notification");
        writer.WriteString("version");
        return writer.CreateMessage();
    }
}
