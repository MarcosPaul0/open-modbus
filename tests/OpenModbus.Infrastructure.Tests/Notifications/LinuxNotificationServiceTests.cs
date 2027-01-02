using OpenModbus.Application.Notifications;
using OpenModbus.Infrastructure.Notifications;

namespace OpenModbus.Infrastructure.Tests.Notifications;

public sealed class LinuxNotificationServiceTests : IAsyncLifetime
{
    private readonly IsolatedBus _bus = new();
    private readonly FakeNotificationServer _server;
    private readonly LinuxNotificationService _service;

    public LinuxNotificationServiceTests() => (_server, _service) = (new(_bus.Address), new(_bus.Address));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _server.StartAsync();

    public ValueTask DisposeAsync()
    {
        _service.Dispose();
        _server.Dispose();
        _bus.Dispose();
        return default;
    }

    [Fact(DisplayName = "BACK-01 BACK-15 the desktop receives the title and the body once, as plain text, with the characters that were typed")]
    public async Task Sends()
    {
        Assert.Null(await SendAsync("<b>High</b> & low"));

        Assert.Equal(("<b>High</b> & low", "Boiler 1 · a < 5"), await _server.Received.Reader.ReadAsync(Token));
        Assert.False(_server.Received.Reader.TryRead(out _));
    }

    [Theory(DisplayName = "BACK-15 the body goes as markup that shows what was typed only to the service that reads markup in it")]
    [InlineData(true, "&lt;b&gt;Boiler&lt;/b&gt; &amp;amp; 1")]
    [InlineData(false, "<b>Boiler</b> &amp; 1")]
    public async Task EscapesForMarkup(bool readsMarkup, string body)
    {
        _server.ReadsMarkup = readsMarkup;

        Assert.Null(await _service.SendAsync(new("<b>High</b>", "<b>Boiler</b> &amp; 1", IsAlert: true), Token));

        Assert.Equal(("<b>High</b>", body), await _server.Received.Reader.ReadAsync(Token));
    }

    [Fact(DisplayName = "BACK-07 a click tells which of the last 100 notifications it is about, and one of another program or an older one tells nothing")]
    public async Task HearsClick()
    {
        var clicked = System.Threading.Channels.Channel.CreateUnbounded<string>();
        _service.Clicked += (_, notification) => clicked.Writer.TryWrite(notification.Title);
        List<uint> ids = [];
        for (var number = 1; number <= 101; number++)
        {
            Assert.Null(await SendAsync($"{number}"));
            ids.Add(_server.LastId);
        }

        Assert.Equal(101, ids.Distinct().Count());
        _server.Click(ids[100] + 1);
        _server.Click(ids[1], "another action");
        _server.Click(ids[0]);
        _server.Click(ids[1]);
        _server.Click(ids[100]);

        Assert.Equal("2", await clicked.Reader.ReadAsync(Token));
        Assert.Equal("101", await clicked.Reader.ReadAsync(Token));
    }

    [Fact(DisplayName = "BACK-07 a click after the service started again is not taken for one on a notification from before, which had the same ID")]
    public async Task ForgetsAfterRestart()
    {
        var clicked = System.Threading.Channels.Channel.CreateUnbounded<string>();
        _service.Clicked += (_, notification) => clicked.Writer.TryWrite(notification.Title);
        Assert.Null(await SendAsync("before"));
        var id = _server.LastId;

        await _server.DisappearAsync();
        await _server.AppearAsync();
        _server.Click(id);
        Assert.Null(await SendAsync("after"));
        _server.Click(_server.LastId);

        Assert.Equal("after", await clicked.Reader.ReadAsync(Token));
    }

    [Fact(DisplayName = "BACK-09 a notification that the service refuses because the same one is on the screen is not a failure")]
    public async Task AlreadyOnScreen()
    {
        _server.Refusal = "org.freedesktop.Notifications.Error.ExcessNotificationGeneration";

        Assert.Null(await SendAsync("1"));
    }

    [Fact(DisplayName = "BACK-09 a desktop without the service is a failure, and one that starts later receives the next notification")]
    public async Task ServiceStartsLater()
    {
        await _server.DisappearAsync();
        Assert.Equal(NotificationFailure.Unavailable, await SendAsync("1"));

        await _server.AppearAsync();
        Assert.Null(await SendAsync("2"));
        Assert.Equal("2", (await _server.Received.Reader.ReadAsync(Token)).Title);
    }

    [Fact(DisplayName = "BACK-09 a notification that the service refuses is a failure, and the next one is sent")]
    public async Task ServiceRefuses()
    {
        _server.Refusal = "org.freedesktop.DBus.Error.Failed";
        Assert.Equal(NotificationFailure.Refused, await SendAsync("1"));

        _server.Refusal = null;
        Assert.Null(await SendAsync("2"));
    }

    [Fact(DisplayName = "BACK-09 a computer without a session bus, or whose bus ended, is a failure and not an error")]
    public async Task NoBus()
    {
        using var none = new LinuxNotificationService(null);
        Assert.Equal(NotificationFailure.Unavailable, await none.SendAsync(new("1", "", IsAlert: true), Token));

        Assert.Null(await SendAsync("1"));
        _bus.Dispose();
        Assert.Equal(NotificationFailure.Unavailable, await SendAsync("2"));
        Assert.Equal(NotificationFailure.Unavailable, await SendAsync("3"));
    }

    private Task<NotificationFailure?> SendAsync(string title) => _service.SendAsync(new(title, "Boiler 1 · a < 5", IsAlert: true), Token);
}
