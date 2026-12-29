using Microsoft.Extensions.Time.Testing;

namespace OpenModbus.Application.Tests;

/// <summary>A clock that a test moves, and that tells when someone started to wait for it.</summary>
internal sealed class ObservedTime : FakeTimeProvider
{
    private readonly SemaphoreSlim _waits = new(0);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        _waits.Release();
        return timer;
    }

    /// <summary>Moves the clock after someone started to wait, because a wait that starts later would miss it.</summary>
    public async Task PassAsync(TimeSpan time)
    {
        await _waits.WaitAsync(TestContext.Current.CancellationToken);
        Advance(time);
    }
}
