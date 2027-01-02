using Microsoft.Extensions.Time.Testing;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>A clock that a test moves, and that knows whether the observation waits for its next cycle.</summary>
internal sealed class ObservedTime : FakeTimeProvider
{
    // Entered again by the same thread, because moving the clock may start the next wait at once.
    private readonly Lock _gate = new();
    private static readonly TimeSpan _longestSilence = TimeSpan.FromMilliseconds(5);
    private readonly HashSet<Wait> _waits = [];
    private TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Whether the silence that a serial line needs before each request passes by itself.</summary>
    public bool SkipsSilence { get; set; }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        lock (_gate)
        {
            var wait = new Wait(this, callback, dueTime);
            wait.Timer = base.CreateTimer(wait.End, state, dueTime, period);
            _waits.Add(wait);
            _started.TrySetResult();
            _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            if (SkipsSilence && dueTime > TimeSpan.Zero && dueTime <= _longestSilence)
            {
                ThreadPool.QueueUserWorkItem(_ => Advance(dueTime));
            }

            return wait;
        }
    }

    /// <summary>Lets the next cycle start, after the current one ended.</summary>
    // The clock stands still during a cycle, or moves only the silence of a serial line, so the wait is about a second. Tests that use it have another timeout.
    public Task NextCycleAsync(CancellationToken cancellationToken) =>
        PassAsync(TimeSpan.FromSeconds(1), wait => wait.Time <= TimeSpan.FromSeconds(1) && wait.Time > TimeSpan.FromSeconds(SkipsSilence ? 0.8 : 0.999), cancellationToken);

    // Nobody may start or give up a wait while the clock moves: a wait that was worked out before would start after.
    private async Task PassAsync(TimeSpan time, Func<Wait, bool> isAwaited, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task started;
            lock (_gate)
            {
                if (_waits.Any(isAwaited))
                {
                    Advance(time);
                    return;
                }

                started = _started.Task;
            }

            await started.WaitAsync(cancellationToken);
        }
    }

    private sealed class Wait(ObservedTime clock, TimerCallback callback, TimeSpan time) : ITimer
    {
        public ITimer? Timer { get; set; }

        public TimeSpan Time => time;

        public void End(object? state)
        {
            Forget();
            callback(state);
        }

        public bool Change(TimeSpan dueTime, TimeSpan period) => Timer!.Change(dueTime, period);

        public void Dispose()
        {
            Forget();
            Timer?.Dispose();
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        private void Forget()
        {
            lock (clock._gate)
            {
                clock._waits.Remove(this);
            }
        }
    }
}
