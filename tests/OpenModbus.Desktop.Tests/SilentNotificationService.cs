using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Tests;

/// <summary>Keeps the tests away from the desktop of whoever runs them.</summary>
internal sealed class SilentNotificationService : INotificationService
{
    public event EventHandler<Notification>? Clicked
    {
        add { }
        remove { }
    }

    public Task<NotificationFailure?> SendAsync(Notification notification, CancellationToken cancellationToken) => Task.FromResult<NotificationFailure?>(null);
}
