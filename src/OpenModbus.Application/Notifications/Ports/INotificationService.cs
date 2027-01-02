namespace OpenModbus.Application.Notifications;

/// <summary>The notifications of the operating system.</summary>
public interface INotificationService
{
    /// <returns>Why the user does not see it, or null when the service accepted it.</returns>
    Task<NotificationFailure?> SendAsync(Notification notification, CancellationToken cancellationToken);
}
