using OpenModbus.Application.Notifications;
using OpenModbus.Infrastructure.Notifications;

namespace OpenModbus.Infrastructure.Tests.Notifications;

public sealed class LinuxNotificationServiceTests : IAsyncLifetime
{
    private readonly IsolatedBus _bus = new();
    private readonly FakePortal _portal;
    private readonly LinuxNotificationService _service;

    public LinuxNotificationServiceTests() => (_portal, _service) = (new(_bus.Address), new(_bus.Address, "GNOME"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _portal.StartAsync();

    public ValueTask DisposeAsync()
    {
        _service.Dispose();
        _portal.Dispose();
        _bus.Dispose();
        return default;
    }

    [Fact(DisplayName = "BACK-01 BACK-15 the portal receives the title and the body once, as plain text, with the characters that were typed")]
    public async Task Sends()
    {
        Assert.Null(await SendAsync("<b>High</b> & low"));

        Assert.Equal(("<b>High</b> & low", "Boiler 1 · a < 5"), await _portal.Received.Reader.ReadAsync(Token));
        Assert.False(_portal.Received.Reader.TryRead(out _));
    }

    [Theory(DisplayName = "BACK-15 the body goes as markup that shows what was typed only to the desktop that reads markup in it")]
    [InlineData("KDE", "&lt;b&gt;Boiler&lt;/b&gt; &amp;amp; 1")]
    [InlineData("plasma:KDE", "&lt;b&gt;Boiler&lt;/b&gt; &amp;amp; 1")]
    [InlineData("ubuntu:GNOME", "<b>Boiler</b> &amp; 1")]
    [InlineData(null, "<b>Boiler</b> &amp; 1")]
    public async Task EscapesForMarkup(string? desktop, string body)
    {
        using var service = new LinuxNotificationService(_bus.Address, desktop);

        Assert.Null(await service.SendAsync(new("<b>High</b>", "<b>Boiler</b> &amp; 1", IsAlert: true), Token));

        Assert.Equal(("<b>High</b>", body), await _portal.Received.Reader.ReadAsync(Token));
    }

    [Fact(DisplayName = "BACK-07 a click tells which of the last 100 notifications it is about, and one of another program or an older one tells nothing")]
    public async Task HearsClick()
    {
        var clicked = System.Threading.Channels.Channel.CreateUnbounded<string>();
        _service.Clicked += (_, notification) => clicked.Writer.TryWrite(notification.Title);
        List<string> ids = [];
        for (var number = 1; number <= 101; number++)
        {
            Assert.Null(await SendAsync($"{number}"));
            ids.Add(_portal.LastId!);
        }

        Assert.Equal(101, ids.Distinct().Count());
        _portal.Click("another program");
        _portal.Click(ids[0]);
        _portal.Click(ids[1]);
        _portal.Click(ids[100]);

        Assert.Equal("2", await clicked.Reader.ReadAsync(Token));
        Assert.Equal("101", await clicked.Reader.ReadAsync(Token));
    }

    [Fact(DisplayName = "BACK-09 a desktop without the portal is a failure, and one that starts later receives the next notification")]
    public async Task PortalStartsLater()
    {
        await _portal.DisappearAsync();
        Assert.Equal(NotificationFailure.Unavailable, await SendAsync("1"));

        await _portal.AppearAsync();
        Assert.Null(await SendAsync("2"));
        Assert.Equal("2", (await _portal.Received.Reader.ReadAsync(Token)).Title);
    }

    [Fact(DisplayName = "BACK-09 a notification that the portal refuses is a failure, and the next one is sent")]
    public async Task PortalRefuses()
    {
        _portal.RefusesNotifications = true;
        Assert.Equal(NotificationFailure.Refused, await SendAsync("1"));

        _portal.RefusesNotifications = false;
        Assert.Null(await SendAsync("2"));
    }

    [Fact(DisplayName = "BACK-09 a computer without a session bus, or whose bus ended, is a failure and not an error")]
    public async Task NoBus()
    {
        using var none = new LinuxNotificationService(null, null);
        Assert.Equal(NotificationFailure.Unavailable, await none.SendAsync(new("1", "", IsAlert: true), Token));

        Assert.Null(await SendAsync("1"));
        _bus.Dispose();
        Assert.Equal(NotificationFailure.Unavailable, await SendAsync("2"));
        Assert.Equal(NotificationFailure.Unavailable, await SendAsync("3"));
    }

    private Task<NotificationFailure?> SendAsync(string title) => _service.SendAsync(new(title, "Boiler 1 · a < 5", IsAlert: true), Token);
}
