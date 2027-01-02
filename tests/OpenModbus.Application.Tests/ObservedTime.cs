using Microsoft.Extensions.Time.Testing;

namespace OpenModbus.Application.Tests;

/// <summary>A clock that a test moves, and that knows whether someone waits for it.</summary>
internal sealed class ObservedTime : FakeTimeProvider
{
    // Entered again by the same thread, because moving the clock may start the next wait at once.
    private readonly Lock _gate = new();
    private readonly HashSet<Wait> _waits = [];
    private TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        lock (_gate)
        {
            var wait = new Wait(this, callback, dueTime);
            wait.Timer = base.CreateTimer(wait.End, state, dueTime, period);
            _waits.Add(wait);
            _started.TrySetResult();
            _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return wait;
        }
    }

    /// <summary>Whether someone waits for the clock to move.</summary>
    public bool IsAwaited
    {
        get
        {
            lock (_gate)
            {
                return _waits.Count > 0;
            }
        }
    }

    /// <summary>Moves the clock after someone started to wait, because a wait that starts later would miss it.</summary>
    public Task PassAsync(TimeSpan time) => PassAsync(time, _ => true, TestContext.Current.CancellationToken);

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
