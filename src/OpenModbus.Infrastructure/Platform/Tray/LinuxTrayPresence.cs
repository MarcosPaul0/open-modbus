using OpenModbus.Application.Background;
using Tmds.DBus.Protocol;

namespace OpenModbus.Infrastructure.Platform;

/// <summary>
/// A tray of Linux has two parts: a watcher, where the icons register, and a host, which draws them. They may be
/// different processes, so a watcher alone does not mean that an icon is visible.
/// </summary>
/// <param name="address">Where the session bus is, or null when there is none.</param>
internal sealed class LinuxTrayPresence(string? address, TimeProvider time) : ITrayPresence, IDisposable
{
    private const string Watcher = "org.kde.StatusNotifierWatcher";
    private const string WatcherPath = "/StatusNotifierWatcher";
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(5);

    private readonly Lock _gate = new();
    private DBusConnection? _bus;
    private int _lastLook;
    private bool _isAvailable;

    public event EventHandler? Changed;

    public bool IsAvailable
    {
        get
        {
            lock (_gate)
            {
                return _isAvailable;
            }
        }
    }

    public async Task StartAsync()
    {
        if (address is null)
        {
            return;
        }

        try
        {
            // A bus that answers later still tells of the tray, so nothing is cancelled when the time is over.
            await FollowAsync(_bus = new(address)).WaitAsync(_patience, time).ConfigureAwait(false);
        }
        catch (Exception error) when (error is DBusExceptionBase or TimeoutException or ObjectDisposedException)
        {
            // Without an answer there is no tray, which is where this starts.
        }
    }

    public void Dispose() => _bus?.Dispose();

    private async Task FollowAsync(DBusConnection bus)
    {
        await bus.ConnectAsync().ConfigureAwait(false);

        // Before the first look, so that no change is missed.
        await WatchAsync(bus, new() { Type = MessageType.Signal, Interface = "org.freedesktop.DBus", Member = "NameOwnerChanged", Arg0 = Watcher }).ConfigureAwait(false);
        await WatchAsync(bus, new() { Type = MessageType.Signal, Interface = Watcher, Member = "StatusNotifierHostRegistered" }).ConfigureAwait(false);
        await WatchAsync(bus, new() { Type = MessageType.Signal, Interface = Watcher, Member = "StatusNotifierHostUnregistered" }).ConfigureAwait(false);
        await LookAsync(bus).ConfigureAwait(false);
    }

    private async Task WatchAsync(DBusConnection bus, MatchRule rule) =>
        await bus.AddMatchAsync(
            rule,
            async (Tmds.DBus.Protocol.Notification signal) =>
            {
                if (signal.IsCompletion)
                {
                    // The bus is gone, and the icons with it.
                    Show(false, Interlocked.Increment(ref _lastLook));
                }
                else
                {
                    await LookAsync(bus).ConfigureAwait(false);
                }
            },
            flags: ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed).ConfigureAwait(false);

    private async Task LookAsync(DBusConnection bus)
    {
        var look = Interlocked.Increment(ref _lastLook);
        bool hasHost;
        try
        {
            hasHost = await bus.CallMethodAsync(Question(bus), (message, _) => message.GetBodyReader().ReadVariantValue().GetBool()).WaitAsync(_patience, time).ConfigureAwait(false);
        }
        catch (Exception error) when (error is DBusExceptionBase or TimeoutException or ObjectDisposedException)
        {
            hasHost = false;
        }

        Show(hasHost, look);
    }

    private void Show(bool isAvailable, int look)
    {
        lock (_gate)
        {
            // An older answer must not replace a newer one.
            if (look != Volatile.Read(ref _lastLook) || _isAvailable == isAvailable)
            {
                return;
            }

            _isAvailable = isAvailable;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static MessageBuffer Question(DBusConnection bus)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(Watcher, WatcherPath, "org.freedesktop.DBus.Properties", "Get", "ss", MessageFlags.NoAutoStart);
        writer.WriteString(Watcher);
        writer.WriteString("IsStatusNotifierHostRegistered");
        return writer.CreateMessage();
    }
}
