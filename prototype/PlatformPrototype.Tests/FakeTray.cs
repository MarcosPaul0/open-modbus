using Tmds.DBus.Protocol;

namespace OpenModbus.PlatformPrototype.Tests;

/// <summary>Plays the desktop's tray: a watcher that owns the name, and a host that draws the icons.</summary>
internal sealed class FakeTray(string address) : IPathMethodHandler
{
    private const string Name = "org.kde.StatusNotifierWatcher";
    private readonly DBusConnection _bus = new(address);
    private bool _hasHost = true;

    public string Path => "/StatusNotifierWatcher";
    public bool HandlesChildPaths => false;

    public async Task StartAsync()
    {
        await _bus.ConnectAsync();
        _bus.AddMethodHandler(this);
        await AppearAsync();
    }

    public Task AppearAsync() => _bus.RequestNameAsync(Name);

    public Task DisappearAsync() => _bus.ReleaseNameAsync(Name);

    public void SetHost(bool present)
    {
        _hasHost = present;
        using var writer = _bus.GetMessageWriter();
        writer.WriteSignalHeader(null, Path, Name, present ? "StatusNotifierHostRegistered" : "StatusNotifierHostUnregistered");
        _bus.TrySendMessage(writer.CreateMessage());
    }

    public ValueTask HandleMethodAsync(MethodContext context)
    {
        if (context.IsPropertiesInterfaceRequest)
        {
            using var writer = context.CreateReplyWriter("v");
            writer.WriteVariant(VariantValue.Bool(_hasHost));
            context.Reply(writer.CreateMessage());
        }

        return default;
    }
}
