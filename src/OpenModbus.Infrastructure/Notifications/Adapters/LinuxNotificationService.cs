using OpenModbus.Application.Notifications;
using Tmds.DBus.Protocol;
using Notification = OpenModbus.Application.Notifications.Notification;

namespace OpenModbus.Infrastructure.Notifications;

/// <summary>
/// Asks the portal of the desktop, which every Linux desktop has, with or without a sandbox. Nothing is checked before,
/// so a portal that starts later works from the next notification on.
/// </summary>
/// <param name="address">Where the session bus is, or null when there is none.</param>
internal sealed class LinuxNotificationService(string? address) : INotificationService, IDisposable
{
    private const string Portal = "org.freedesktop.portal.Desktop";
    private const string PortalPath = "/org/freedesktop/portal/desktop";
    private const string PortalInterface = "org.freedesktop.portal.Notification";
    private const string NoService = "org.freedesktop.DBus.Error.ServiceUnknown";

    private readonly SemaphoreSlim _oneOpening = new(1, 1);
    private DBusConnection? _bus;

    public LinuxNotificationService()
        : this(DBusAddress.Session)
    {
    }

    public async Task<NotificationFailure?> SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        DBusConnection? bus = null;
        try
        {
            bus = await OpenAsync(cancellationToken).ConfigureAwait(false);
            if (bus is null)
            {
                return NotificationFailure.Unavailable;
            }

            await bus.CallMethodAsync(Request(bus, notification)).WaitAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (DBusErrorReplyException error)
        {
            return error.ErrorName == NoService ? NotificationFailure.Unavailable : NotificationFailure.Refused;
        }
        catch (DBusExceptionBase)
        {
            // The bus is gone. The next notification looks for it again.
            Forget(bus);
            return NotificationFailure.Unavailable;
        }
    }

    public void Dispose()
    {
        _bus?.Dispose();
        _oneOpening.Dispose();
    }

    private async Task<DBusConnection?> OpenAsync(CancellationToken cancellationToken)
    {
        if (address is null)
        {
            return null;
        }

        await _oneOpening.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_bus is { } open)
            {
                return open;
            }

            var bus = new DBusConnection(address);
            try
            {
                await bus.ConnectAsync().AsTask().WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                bus.Dispose();
                throw;
            }

            return _bus = bus;
        }
        finally
        {
            _oneOpening.Release();
        }
    }

    private void Forget(DBusConnection? bus)
    {
        if (bus is not null && Interlocked.CompareExchange(ref _bus, null, bus) == bus)
        {
            bus.Dispose();
        }
    }

    private static MessageBuffer Request(DBusConnection bus, Notification notification)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Portal, PortalPath, PortalInterface, "AddNotification", "sa{sv}");

        // One of its own for each, because the portal replaces a notification that has the same one.
        writer.WriteString(Guid.NewGuid().ToString());
        writer.WriteDictionary(new Dictionary<string, VariantValue> { ["title"] = notification.Title, ["body"] = notification.Body });
        return writer.CreateMessage();
    }
}
