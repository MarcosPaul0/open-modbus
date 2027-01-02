using System.Threading.Channels;
using Tmds.DBus.Protocol;

namespace OpenModbus.Infrastructure.Tests.Notifications;

/// <summary>Plays the desktop's notification service and keeps what it receives.</summary>
internal sealed class FakeNotificationServer(string address) : IPathMethodHandler, IDisposable
{
    private const string Name = "org.freedesktop.Notifications";
    private readonly DBusConnection _bus = new(address);

    public Channel<(string Title, string Body)> Received { get; } = Channel.CreateUnbounded<(string, string)>();

    /// <summary>The error that it answers to a notification, or null while it accepts them.</summary>
    public string? Refusal { get; set; }

    public bool ReadsMarkup { get; set; }

    /// <summary>The ID that it gave to the last notification.</summary>
    public uint LastId { get; private set; }

    public string Path => "/org/freedesktop/Notifications";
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

    /// <summary>Tells that the user clicked a notification, as the service tells every program.</summary>
    public void Click(uint id, string action = "default")
    {
        using var writer = _bus.GetMessageWriter();
        writer.WriteSignalHeader(null, Path, Name, "ActionInvoked", "us");
        writer.WriteUInt32(id);
        writer.WriteString(action);
        _bus.TrySendMessage(writer.CreateMessage());
    }

    public ValueTask HandleMethodAsync(MethodContext context)
    {
        if (context.Request.MemberAsString == "GetCapabilities")
        {
            using var writer = context.CreateReplyWriter("as");
            string[] abilities = ReadsMarkup ? ["body", "actions", "body-markup"] : ["body", "actions"];
            writer.WriteArray(abilities);
            context.Reply(writer.CreateMessage());
        }
        else if (Refusal is { } refusal)
        {
            context.ReplyError(refusal, "refused by the test");
        }
        else
        {
            var reader = context.Request.GetBodyReader();
            reader.ReadString();
            reader.ReadUInt32();
            reader.ReadString();
            var (title, body) = (reader.ReadString(), reader.ReadString());

            // Without this action a click tells nothing to the program.
            Assert.Contains("default", reader.ReadArrayOfString());
            LastId++;
            Received.Writer.TryWrite((title, body));
            using var writer = context.CreateReplyWriter("u");
            writer.WriteUInt32(LastId);
            context.Reply(writer.CreateMessage());
        }

        return default;
    }
}
