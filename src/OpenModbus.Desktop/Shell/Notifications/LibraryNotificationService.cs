using System.Runtime.InteropServices;
using Avalonia.Labs.Notifications;
using Avalonia.Threading;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Shell;

/// <summary>Windows and macOS, where the library talks to the system.</summary>
internal sealed class LibraryNotificationService : INotificationService
{
    // The library keeps each one until it is closed, and the application may run for months.
    private const int MostKept = 100;
    private readonly Queue<INativeNotification> _kept = new();

    public async Task<NotificationFailure?> SendAsync(Notification notification, CancellationToken cancellationToken) =>
        await Dispatcher.UIThread.InvokeAsync(() => Send(notification), DispatcherPriority.Normal, cancellationToken);

    private NotificationFailure? Send(Notification notification)
    {
        if (NativeNotificationManager.Current?.CreateNotification(null) is not { } native)
        {
            return NotificationFailure.Unavailable;
        }

        (native.Title, native.Message) = (notification.Title, notification.Body);
        try
        {
            native.Show();
            _kept.Enqueue(native);
            if (_kept.Count > MostKept)
            {
                _kept.Dequeue().Close();
            }

            return null;
        }
        catch (COMException)
        {
            return NotificationFailure.Refused;
        }
    }
}
