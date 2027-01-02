using OpenModbus.Application.Notifications;
using OpenModbus.Application.Tests.Reading;

namespace OpenModbus.Application.Tests.Notifications;

public sealed class NotificationSenderTests
{
    private readonly ScriptedNotificationService _service = new();
    private readonly ObservedTime _time = new();
    private readonly NotificationSender _sender;

    public NotificationSenderTests() => _sender = new(_service, _time);

    [Fact(DisplayName = "BACK-09 a service that does not answer within 5 s failed")]
    public async Task GivesUp()
    {
        var sending = _sender.SendAsync(() => Named("1"));
        await _service.NextAsync();

        _time.Advance(TimeSpan.FromSeconds(4.9));
        Assert.False(sending.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(0.1));

        Assert.Equal(NotificationFailure.NoAnswer, await sending);
    }

    [Fact(DisplayName = "BACK-10 a slow service does not delay the next notification, and each one gets its own answer")]
    public async Task DoesNotWait()
    {
        var (first, second) = (_sender.SendAsync(() => Named("1")), _sender.SendAsync(() => Named("2")));
        var (one, two) = (await _service.NextAsync(), await _service.NextAsync());
        Assert.Equal(("1", "2"), (one.Notification.Title, two.Notification.Title));

        two.Answer.SetResult(null);
        Assert.Null(await second);
        one.Answer.SetResult(NotificationFailure.Refused);
        Assert.Equal(NotificationFailure.Refused, await first);
    }

    [Fact(DisplayName = "BACK-09 at most 20 wait for a service that hangs, and after it answers others are sent")]
    public async Task LimitsWaiting()
    {
        var waiting = Enumerable.Range(1, NotificationSender.MostWaiting).Select(number => _sender.SendAsync(() => Named($"{number}"))).ToList();

        Assert.Equal(NotificationFailure.NoAnswer, await _sender.SendAsync(() => Named("21")));
        foreach (var _ in waiting)
        {
            (await _service.NextAsync()).Answer.SetResult(null);
        }

        Assert.All(await Task.WhenAll(waiting), Assert.Null);
        _ = _sender.SendAsync(() => Named("22"));
        Assert.Equal("22", (await _service.NextAsync()).Notification.Title);
    }

    private static Notification Named(string title) => new(title, "", IsAlert: true);
}
