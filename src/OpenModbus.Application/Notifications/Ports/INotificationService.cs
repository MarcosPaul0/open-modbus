namespace OpenModbus.Application.Notifications;

/// <summary>The notifications of the operating system.</summary>
public interface INotificationService
{
    /// <summary>The user clicked this one. It comes from any thread.</summary>
    event EventHandler<Notification>? Clicked;

    /// <returns>Why the user does not see it, or null when the service accepted it.</returns>
    Task<NotificationFailure?> SendAsync(Notification notification, CancellationToken cancellationToken);
}
