using Microsoft.Extensions.Time.Testing;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>A clock that a test moves, and that tells when the observation started to wait for its next cycle.</summary>
internal sealed class ObservedTime : FakeTimeProvider
{
    private readonly SemaphoreSlim _cycles = new(0);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);

        // The clock stands still during a cycle, so the wait is a whole second. Tests that use it have another timeout.
        if (dueTime == TimeSpan.FromSeconds(1))
        {
            _cycles.Release();
        }

        return timer;
    }

    /// <summary>Lets the next cycle start, after the current one ended.</summary>
    public async Task NextCycleAsync(CancellationToken cancellationToken)
    {
        await _cycles.WaitAsync(cancellationToken);
        Advance(TimeSpan.FromSeconds(1));
    }
}
