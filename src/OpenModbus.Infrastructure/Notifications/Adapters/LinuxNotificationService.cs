using OpenModbus.Application.Notifications;
using Tmds.DBus.Protocol;
using Notification = OpenModbus.Application.Notifications.Notification;

namespace OpenModbus.Infrastructure.Notifications;

/// <summary>
/// Asks the notification service of the desktop, and not the portal: Plasma ignores a click on what came through the
/// portal from a program without an installed desktop file. Nothing is checked before, so a service that starts later
/// works from the next notification on.
/// </summary>
/// <param name="address">Where the session bus is, or null when there is none.</param>
internal sealed class LinuxNotificationService(string? address) : INotificationService, IDisposable
{
    private const string Service = "org.freedesktop.Notifications";
    private const string ServicePath = "/org/freedesktop/Notifications";
    private const string NoService = "org.freedesktop.DBus.Error.ServiceUnknown";

    // Plasma answers it to the same notification twice within a second, and the first one is on the screen.
    private const string AlreadyShown = "org.freedesktop.Notifications.Error.ExcessNotificationGeneration";

    // The name that the specification gives to a click on the notification itself.
    private const string Click = "default";

    // Who clicks an older one only finds that nothing happens, and the application may run for months.
    private const int MostKept = 100;

    private readonly SemaphoreSlim _oneOpening = new(1, 1);
    private readonly OrderedDictionary<uint, Notification> _sent = [];
    private DBusConnection? _bus;

    public LinuxNotificationService()
        : this(DBusAddress.Session)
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

            // Each time, because another service may have taken the place of the last one.
            var abilities = await bus.CallMethodAsync(AskAbilities(bus), static (message, _) => message.GetBodyReader().ReadArrayOfString()).WaitAsync(cancellationToken).ConfigureAwait(false);
            var request = Request(bus, notification, readsMarkup: abilities.Contains("body-markup"));
            Keep(await bus.CallMethodAsync(request, static (message, _) => message.GetBodyReader().ReadUInt32()).WaitAsync(cancellationToken).ConfigureAwait(false), notification);
            return null;
        }
        catch (DBusErrorReplyException error) when (error.ErrorName == AlreadyShown)
        {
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

    private async Task HearClicksAsync(DBusConnection bus)
    {
        await bus.AddMatchAsync(
            new() { Type = MessageType.Signal, Path = ServicePath, Interface = Service, Member = "ActionInvoked" },
            static (message, _) =>
            {
                var reader = message.GetBodyReader();
                return (Id: reader.ReadUInt32(), Action: reader.ReadString());
            },
            (Notification<(uint Id, string Action)> signal) =>
            {
                // The service tells every program, so the click may be on a notification of another one.
                if (signal.HasValue && signal.Value.Action == Click && Find(signal.Value.Id) is { } clicked)
                {
                    Clicked?.Invoke(this, clicked);
                }
            }).ConfigureAwait(false);

        // A new service counts from the start, and would give the IDs of these to notifications of other programs.
        await bus.AddMatchAsync(
            new() { Type = MessageType.Signal, Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus", Member = "NameOwnerChanged", Arg0 = Service },
            static (_, _) => true,
            (Notification<bool> _) => ForgetSent()).ConfigureAwait(false);
    }

    private void Keep(uint id, Notification notification)
    {
        lock (_sent)
        {
            _sent[id] = notification;
            if (_sent.Count > MostKept)
            {
                _sent.RemoveAt(0);
            }
        }
    }

    private Notification? Find(uint id)
    {
        lock (_sent)
        {
            return _sent.GetValueOrDefault(id);
        }
    }

    private void ForgetSent()
    {
        lock (_sent)
        {
            _sent.Clear();
        }
    }

    private static MessageBuffer AskAbilities(DBusConnection bus)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Service, ServicePath, Service, "GetCapabilities");
        return writer.CreateMessage();
    }

    private static MessageBuffer Request(DBusConnection bus, Notification notification, bool readsMarkup)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Service, ServicePath, Service, "Notify", "susssasa{sv}i");
        writer.WriteString("OpenModbus");
        writer.WriteUInt32(0); // It replaces no other one.
        writer.WriteString(""); // No icon.
        writer.WriteString(notification.Title);
        writer.WriteString(readsMarkup ? Escape(notification.Body) : notification.Body);
        writer.WriteArray(new[] { Click, "OpenModbus" });
        writer.WriteDictionary(new Dictionary<string, VariantValue>());
        writer.WriteInt32(-1); // The desktop decides for how long.
        return writer.CreateMessage();
    }

    private static string Escape(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);
}
