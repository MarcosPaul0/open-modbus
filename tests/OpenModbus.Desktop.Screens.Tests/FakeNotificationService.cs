using System.Threading.Channels;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>Plays the notifications of the system, and keeps what the user would see.</summary>
internal sealed class FakeNotificationService : INotificationService
{
    private readonly Channel<Notification> _shown = Channel.CreateUnbounded<Notification>();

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

    public async Task<Notification> NextAsync(CancellationToken cancellationToken) => await _shown.Reader.ReadAsync(cancellationToken);

    public bool HasMore => _shown.Reader.TryPeek(out _);
}
