using Tmds.DBus.Protocol;

namespace OpenModbus.PlatformPrototype;

/// <summary>
/// A tray needs two parts: a watcher, where icons register, and a host, which draws them.
/// In KDE they are different processes, so a watcher alone does not mean that icons are visible.
/// </summary>
internal sealed class LinuxTrayDetector : TrayDetector
{
    private const string Watcher = "org.kde.StatusNotifierWatcher";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    private int _lastRefresh;

    public override async Task StartAsync()
    {
        try
        {
            var bus = DBusConnection.Session;
            await WatchAsync(bus, new MatchRule { Type = MessageType.Signal, Interface = "org.freedesktop.DBus", Member = "NameOwnerChanged", Arg0 = Watcher });
            await WatchAsync(bus, new MatchRule { Type = MessageType.Signal, Interface = Watcher, Member = "StatusNotifierHostRegistered" });
            await WatchAsync(bus, new MatchRule { Type = MessageType.Signal, Interface = Watcher, Member = "StatusNotifierHostUnregistered" });
            await RefreshAsync(bus);
        }
        catch (DBusExceptionBase)
        {
            Set(false);
        }
    }

    private async Task WatchAsync(DBusConnection bus, MatchRule rule) =>
        await bus.AddMatchAsync(rule, async (Notification signal) =>
        {
            if (signal.IsCompletion)
            {
                Set(false);
            }
            else
            {
                await RefreshAsync(bus);
            }
        }, flags: ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed);

    private async Task RefreshAsync(DBusConnection bus)
    {
        var refresh = ++_lastRefresh;
        var available = await HostIsRegisteredAsync(bus);

        // An older answer must not replace a newer one.
        if (refresh == _lastRefresh)
        {
            Set(available);
        }
    }

    private static async Task<bool> HostIsRegisteredAsync(DBusConnection bus)
    {
        try
        {
            return await bus.CallMethodAsync(CreateRequest(bus), (message, _) => message.GetBodyReader().ReadVariantValue().GetBool())
                .WaitAsync(_timeout);
        }
        catch (Exception e) when (e is DBusExceptionBase or TimeoutException)
        {
            return false;
        }
    }

    private static MessageBuffer CreateRequest(DBusConnection bus)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Watcher, "/StatusNotifierWatcher", "org.freedesktop.DBus.Properties", "Get", "ss", MessageFlags.NoAutoStart);
        writer.WriteString(Watcher);
        writer.WriteString("IsStatusNotifierHostRegistered");
        return writer.CreateMessage();
    }
}
