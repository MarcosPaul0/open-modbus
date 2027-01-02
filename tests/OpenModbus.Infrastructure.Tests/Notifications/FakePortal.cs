using System.Threading.Channels;
using Tmds.DBus.Protocol;

namespace OpenModbus.Infrastructure.Tests.Notifications;

/// <summary>Plays the desktop's notification service and keeps what it receives.</summary>
internal sealed class FakePortal(string address) : IPathMethodHandler, IDisposable
{
    private const string Name = "org.freedesktop.portal.Desktop";
    private readonly DBusConnection _bus = new(address);

    public Channel<(string Title, string Body)> Received { get; } = Channel.CreateUnbounded<(string, string)>();
    public bool RefusesNotifications { get; set; }

    /// <summary>The ID of the last notification that it received.</summary>
    public string? LastId { get; private set; }

    public string Path => "/org/freedesktop/portal/desktop";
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

    /// <summary>Tells that the user clicked a notification, as the portal tells every program.</summary>
    public void Click(string id)
    {
        using var writer = _bus.GetMessageWriter();
        writer.WriteSignalHeader(null, Path, "org.freedesktop.portal.Notification", "ActionInvoked", "ssav");
        writer.WriteString(id);
        writer.WriteString("open");
        writer.WriteArray(Array.Empty<VariantValue>());
        _bus.TrySendMessage(writer.CreateMessage());
    }

    public ValueTask HandleMethodAsync(MethodContext context)
    {
        if (context.IsPropertiesInterfaceRequest)
        {
            using var writer = context.CreateReplyWriter("v");
            writer.WriteVariant(VariantValue.UInt32(1));
            context.Reply(writer.CreateMessage());
        }
        else if (RefusesNotifications)
        {
            context.ReplyError("org.freedesktop.portal.Error.Failed", "refused by the test");
        }
        else
        {
            var reader = context.Request.GetBodyReader();
            LastId = reader.ReadString();
            var content = reader.ReadDictionaryOfStringToVariantValue();
            Received.Writer.TryWrite((content["title"].GetString(), content["body"].GetString()));
            using var writer = context.CreateReplyWriter(null);
            context.Reply(writer.CreateMessage());
        }

        return default;
    }
}
