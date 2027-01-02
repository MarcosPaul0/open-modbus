using Avalonia.Threading;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Shell;

/// <summary>Brings the user from a notification to what it tells. Nobody asks for it, because it only listens.</summary>
internal sealed class NotificationClicks
{
    private readonly WindowPresence _presence;
    private readonly MainWindowViewModel _shown;

    public NotificationClicks(INotificationService service, WindowPresence presence, MainWindowViewModel shown)
    {
        (_presence, _shown) = (presence, shown);
        service.Clicked += (_, notification) => Dispatcher.UIThread.Post(() => Follow(notification));
    }

    private void Follow(Notification notification)
    {
        // Before the window, so that the user does not see the screen change.
        if (notification.IsAlert)
        {
            _shown.ShowAlerts();
        }

        _presence.Show();
    }
}
