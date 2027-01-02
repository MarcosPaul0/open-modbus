using Avalonia.Threading;

namespace OpenModbus.Desktop.Interaction;

/// <summary>
/// Moves a refresh from any thread to the one of the interface. Requests that come before
/// it ran are the same one, so that hundreds of new values cost one refresh.
/// </summary>
internal sealed class PostedRefresh(Action refresh)
{
    private int _isPosted;

    public void Request()
    {
        if (Interlocked.Exchange(ref _isPosted, 1) == 0)
        {
            Dispatcher.UIThread.Post(() =>
            {
                Volatile.Write(ref _isPosted, 0);
                refresh();
            });
        }
    }
}
