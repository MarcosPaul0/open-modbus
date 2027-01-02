using System.Runtime.InteropServices;
using Avalonia.Labs.Notifications;
using Avalonia.Threading;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Shell;

/// <summary>Windows and macOS, where the library talks to the system. All of it runs in the thread of the interface.</summary>
internal sealed class LibraryNotificationService : INotificationService
{
    // The library keeps each one until it is closed, and the application may run for months.
    private const int MostKept = 100;
    private readonly Queue<(INativeNotification Native, Notification Sent)> _kept = new();
    private INativeNotificationManager? _manager;

    public event EventHandler<Notification>? Clicked;

    public async Task<NotificationFailure?> SendAsync(Notification notification, CancellationToken cancellationToken) =>
        await Dispatcher.UIThread.InvokeAsync(() => Send(notification), DispatcherPriority.Normal, cancellationToken);

    private NotificationFailure? Send(Notification notification)
    {
        if (FindManager()?.CreateNotification(null) is not { } native)
        {
            return NotificationFailure.Unavailable;
        }

        (native.Title, native.Message) = (notification.Title, notification.Body);
        try
        {
            native.Show();
            _kept.Enqueue((native, notification));
            if (_kept.Count > MostKept)
            {
                _kept.Dequeue().Native.Close();
            }

            return null;
        }
        catch (COMException)
        {
            return NotificationFailure.Refused;
        }
    }

    private INativeNotificationManager? FindManager()
    {
        if (_manager is null && NativeNotificationManager.Current is { } found)
        {
            _manager = found;
            found.NotificationCompleted += (_, ended) => Dispatcher.UIThread.Post(() => End(ended));
        }

        return _manager;
    }

    private void End(NativeNotificationCompletedEventArgs ended)
    {
        if (ended.IsActivated && _kept.FirstOrDefault(kept => kept.Native.Id == ended.NotificationId).Sent is { } clicked)
        {
            Clicked?.Invoke(this, clicked);
        }
    }
}
