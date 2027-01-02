using Tmds.DBus.Protocol;

namespace OpenModbus.Infrastructure.Tests.Platform;

/// <summary>Plays the tray of the desktop: a watcher that owns the name, and a host that draws the icons.</summary>
internal sealed class FakeTrayWatcher(string address) : IPathMethodHandler, IDisposable
{
    private const string Name = "org.kde.StatusNotifierWatcher";
    private readonly DBusConnection _bus = new(address);
    private volatile bool _hasHost = true;

    /// <summary>Whether it leaves every question without an answer.</summary>
    public bool IsSilent { get; set; }

    public string Path => "/StatusNotifierWatcher";

    public bool HandlesChildPaths => false;

    public async Task StartAsync()
    {
        await _bus.ConnectAsync();
        _bus.AddMethodHandler(this);
        await AppearAsync();
    }

    public void Dispose() => _bus.Dispose();

    public Task AppearAsync() => _bus.RequestNameAsync(Name);

    public Task DisappearAsync() => _bus.ReleaseNameAsync(Name);

    public void SetHost(bool isThere)
    {
        _hasHost = isThere;
        using var writer = _bus.GetMessageWriter();
        writer.WriteSignalHeader(null, Path, Name, isThere ? "StatusNotifierHostRegistered" : "StatusNotifierHostUnregistered");
        _bus.TrySendMessage(writer.CreateMessage());
    }

    public ValueTask HandleMethodAsync(MethodContext context)
    {
        if (IsSilent)
        {
            context.DisposesAsynchronously = true;
        }
        else if (context.IsPropertiesInterfaceRequest)
        {
            using var writer = context.CreateReplyWriter("v");
            writer.WriteVariant(VariantValue.Bool(_hasHost));
            context.Reply(writer.CreateMessage());
        }

        return default;
    }
}
