using System.Threading.Channels;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>Plays the notifications of the system, and keeps what the user would see.</summary>
internal sealed class FakeNotificationService : INotificationService
{
    private readonly Channel<Notification> _shown = Channel.CreateUnbounded<Notification>();

    public event EventHandler<Notification>? Clicked;

    /// <summary>What it answers, or null while it accepts them.</summary>
    public NotificationFailure? Failure { get; set; }

    public Task<NotificationFailure?> SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        if (Failure is null)
        {
            _shown.Writer.TryWrite(notification);
        }

        return Task.FromResult(Failure);
    }

    /// <summary>The next one that the user sees. One that never comes fails the test, and does not hold the others.</summary>
    public async Task<Notification> NextAsync(CancellationToken cancellationToken) =>
        await _shown.Reader.ReadAsync(cancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);

    /// <summary>The system tells it from a thread of its own.</summary>
    public Task ClickAsync(Notification notification) => Task.Run(() => Clicked?.Invoke(this, notification));

    public bool HasMore => _shown.Reader.TryPeek(out _);
}
