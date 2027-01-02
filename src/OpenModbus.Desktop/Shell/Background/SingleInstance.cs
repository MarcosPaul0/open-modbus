using System.Diagnostics;
using Avalonia.Threading;
using OpenModbus.Application.Background;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Shell;

/// <summary>Makes a second start show the window of the first one, and end.</summary>
internal sealed class SingleInstance(IInstanceGuard guard, WindowPresence presence) : IDisposable
{
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _pause = TimeSpan.FromMilliseconds(50);
    private readonly CancellationTokenSource _serving = new();

    /// <summary>
    /// Takes the place of the running application or calls the one that has it. The place belongs to the thread, so
    /// it waits without leaving it. Nothing is on screen yet.
    /// </summary>
    /// <returns>Whether this one may go on.</returns>
    public static bool TryStart(IInstanceGuard guard, bool isBySystem, Func<Localizer> localizer)
    {
        using var limit = new CancellationTokenSource(_patience);
        var started = Stopwatch.GetTimestamp();

        // The other one may be ending, and then its place is free in a moment.
        while (Stopwatch.GetElapsedTime(started) < _patience)
        {
            if (guard.TryTake())
            {
                return true;
            }

            if (guard.CallAsync(shows: !isBySystem, limit.Token).GetAwaiter().GetResult())
            {
                return false;
            }

            Thread.Sleep(_pause);
        }

        Console.Error.WriteLine(localizer().Texts.OtherInstanceSilent);
        return false;
    }

    /// <summary>Answers the next ones from now on.</summary>
    public void Serve() => _ = guard.ServeAsync(() => Dispatcher.UIThread.InvokeAsync(presence.Show).GetTask(), _serving.Token);

    /// <summary>The application is ending. Who starts now waits for its place.</summary>
    public void Stop() => _serving.Cancel();

    public void Dispose()
    {
        _serving.Cancel();
        _serving.Dispose();
    }
}
