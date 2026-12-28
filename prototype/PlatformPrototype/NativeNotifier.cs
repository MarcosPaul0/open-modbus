using System.Runtime.InteropServices;
using Avalonia.Labs.Notifications;
using Tmds.DBus.Protocol;

namespace OpenModbus.PlatformPrototype;

/// <summary>Sends through the operating system and says whether that is possible.</summary>
internal sealed class NativeNotifier
{
    private const string Portal = "org.freedesktop.portal.Desktop";
    private const string PortalPath = "/org/freedesktop/portal/desktop";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    public async Task<bool> IsAvailableAsync() =>
        OperatingSystem.IsLinux() ? await PortalAcceptsAsync(CreateVersionRequest(DBusConnection.Session)) : NativeNotificationManager.Current is not null;

    /// <returns>False when the service is unavailable.</returns>
    public async Task<bool> SendAsync(string title, string body)
    {
        if (!await IsAvailableAsync())
        {
            return false;
        }

        if (NativeNotificationManager.Current?.CreateNotification(null) is not { } notification)
        {
            // The library gives up for good when the portal starts after the program.
            return OperatingSystem.IsLinux() && await PortalAcceptsAsync(CreateNotificationRequest(DBusConnection.Session, title, body));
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

    private static async Task<bool> PortalAcceptsAsync(MessageBuffer request)
    {
        try
        {
            await DBusConnection.Session.CallMethodAsync(request).WaitAsync(_timeout);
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
        writer.WriteMethodCallHeader(Portal, PortalPath, "org.freedesktop.DBus.Properties", "Get", "ss");
        writer.WriteString("org.freedesktop.portal.Notification");
        writer.WriteString("version");
        return writer.CreateMessage();
    }

    private static MessageBuffer CreateNotificationRequest(DBusConnection bus, string title, string body)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Portal, PortalPath, "org.freedesktop.portal.Notification", "AddNotification", "sa{sv}");
        writer.WriteString(Guid.NewGuid().ToString());
        writer.WriteDictionary(new Dictionary<string, VariantValue> { ["title"] = title, ["body"] = body });
        return writer.CreateMessage();
    }
}
