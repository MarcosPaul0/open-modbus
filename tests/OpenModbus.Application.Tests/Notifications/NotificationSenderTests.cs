using OpenModbus.Application.Diagnostics;
using OpenModbus.Application.Notifications;
using OpenModbus.Application.Tests.Reading;

namespace OpenModbus.Application.Tests.Notifications;

public sealed class NotificationSenderTests
{
    private readonly ScriptedNotificationService _service = new();
    private readonly RecordingLog _log = new();
    private readonly ObservedTime _time = new();
    private readonly NotificationSender _sender;

    public NotificationSenderTests() => _sender = new(_service, _log, _time);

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

    [Fact(DisplayName = "BACK-11 BACK-12 only the first failure after one that was sent is written, with its reason, and the sender fails until one is sent")]
    public async Task WritesFirstFailure()
    {
        var changes = 0;
        _sender.Changed += (_, _) => changes++;

        await AnswerAsync(NotificationFailure.Unavailable);
        await AnswerAsync(NotificationFailure.Refused);
        Assert.Equal((true, 1), (_sender.IsFailing, changes));
        Assert.Equal([new LogEntry.NotificationNotSent(NotificationFailure.Unavailable)], _log.Entries);

        await AnswerAsync(null);
        await AnswerAsync(null);
        Assert.Equal((false, 2), (_sender.IsFailing, changes));

        await AnswerAsync(NotificationFailure.Refused);
        Assert.Equal((true, 3), (_sender.IsFailing, changes));
        Assert.Equal([new LogEntry.NotificationNotSent(NotificationFailure.Unavailable), new LogEntry.NotificationNotSent(NotificationFailure.Refused)], _log.Entries);
    }

    [Fact(DisplayName = "BACK-11 a late answer to an older notification does not hide what happened to a newer one")]
    public async Task FollowsNewest()
    {
        var (first, second) = (_sender.SendAsync(() => Named("1")), _sender.SendAsync(() => Named("2")));
        var (one, two) = (await _service.NextAsync(), await _service.NextAsync());

        two.Answer.SetResult(null);
        await second;
        one.Answer.SetResult(NotificationFailure.NoAnswer);
        await first;

        Assert.False(_sender.IsFailing);
        Assert.Empty(_log.Entries);
    }

    [Fact(DisplayName = "BACK-11 one that is not sent because 20 wait is a failure, until the last that was sent is accepted")]
    public async Task OverflowFails()
    {
        var waiting = Enumerable.Range(1, NotificationSender.MostWaiting).Select(number => _sender.SendAsync(() => Named($"{number}"))).ToList();
        await _sender.SendAsync(() => Named("21"));
        Assert.True(_sender.IsFailing);

        foreach (var _ in waiting)
        {
            (await _service.NextAsync()).Answer.SetResult(null);
        }

        await Task.WhenAll(waiting);
        Assert.False(_sender.IsFailing);
    }

    private async Task AnswerAsync(NotificationFailure? answer)
    {
        var sending = _sender.SendAsync(() => Named("Secret"));
        (await _service.NextAsync()).Answer.SetResult(answer);
        Assert.Equal(answer, await sending);
    }

    private static Notification Named(string title) => new(title, "", IsAlert: true);
}
