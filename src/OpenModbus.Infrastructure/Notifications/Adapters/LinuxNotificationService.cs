using System.Collections.Concurrent;
using OpenModbus.Application.Notifications;
using Tmds.DBus.Protocol;
using Notification = OpenModbus.Application.Notifications.Notification;

namespace OpenModbus.Infrastructure.Notifications;

/// <summary>
/// Asks the portal of the desktop, which every Linux desktop has, with or without a sandbox. Nothing is checked before,
/// so a portal that starts later works from the next notification on.
/// </summary>
/// <param name="address">Where the session bus is, or null when there is none.</param>
/// <param name="desktop">The names of the desktop, with a colon between them, or null when it has none.</param>
internal sealed class LinuxNotificationService(string? address, string? desktop) : INotificationService, IDisposable
{
    private const string Portal = "org.freedesktop.portal.Desktop";
    private const string PortalPath = "/org/freedesktop/portal/desktop";
    private const string PortalInterface = "org.freedesktop.portal.Notification";
    private const string NoService = "org.freedesktop.DBus.Error.ServiceUnknown";

    // Who clicks an older one only finds that nothing happens, and the application may run for months.
    private const int MostKept = 100;

    // The portal defines the body as plain text, but the one of Plasma gives it to a list that reads marks in it.
    private readonly bool _readsMarkup = desktop?.Split(':').Contains("KDE", StringComparer.OrdinalIgnoreCase) == true;
    private readonly SemaphoreSlim _oneOpening = new(1, 1);
    private readonly ConcurrentDictionary<string, Notification> _sent = new();
    private readonly ConcurrentQueue<string> _ids = new();
    private DBusConnection? _bus;

    public LinuxNotificationService()
        : this(DBusAddress.Session, Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"))
    {
    }

    public event EventHandler<Notification>? Clicked;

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

            await bus.CallMethodAsync(Request(bus, notification, Keep(notification))).WaitAsync(cancellationToken).ConfigureAwait(false);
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
                await HearClicksAsync(bus).WaitAsync(cancellationToken).ConfigureAwait(false);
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

    private async Task HearClicksAsync(DBusConnection bus) =>
        await bus.AddMatchAsync(
            new() { Type = MessageType.Signal, Path = PortalPath, Interface = PortalInterface, Member = "ActionInvoked" },
            static (message, _) => message.GetBodyReader().ReadString(),
            (Notification<string> signal) =>
            {
                // The portal tells every program, so the click may be on a notification of another one.
                if (signal.HasValue && _sent.TryGetValue(signal.Value, out var clicked))
                {
                    Clicked?.Invoke(this, clicked);
                }
            }).ConfigureAwait(false);

    /// <returns>An ID of its own, because the portal replaces a notification that has the same one.</returns>
    private string Keep(Notification notification)
    {
        var id = Guid.NewGuid().ToString();
        _sent[id] = notification;
        _ids.Enqueue(id);
        if (_ids.Count > MostKept && _ids.TryDequeue(out var oldest))
        {
            _sent.TryRemove(oldest, out _);
        }

        return id;
    }

    private MessageBuffer Request(DBusConnection bus, Notification notification, string id)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Portal, PortalPath, PortalInterface, "AddNotification", "sa{sv}");
        writer.WriteString(id);
        writer.WriteDictionary(new Dictionary<string, VariantValue> { ["title"] = notification.Title, ["body"] = BodyOf(notification), ["default-action"] = "open" });
        return writer.CreateMessage();
    }

    private string BodyOf(Notification notification) => _readsMarkup
        ? notification.Body.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal)
        : notification.Body;
}
