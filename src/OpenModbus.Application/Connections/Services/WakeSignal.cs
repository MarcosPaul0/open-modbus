namespace OpenModbus.Application.Connections;

/// <summary>Ends a wait in the background when something changes.</summary>
internal sealed class WakeSignal(TimeProvider time)
{
    private readonly Lock _gate = new();
    private TaskCompletionSource _woken = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Ends at the next wake. Take it before looking for work, so that what happens between the two still counts.</summary>
    public Task Next()
    {
        lock (_gate)
        {
            return _woken.Task;
        }
    }

    public void Wake()
    {
        lock (_gate)
        {
            _woken.TrySetResult();
            _woken = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <summary>Waits for a wake, but no longer than a limit.</summary>
    public async Task WaitAsync(Task woken, TimeSpan limit, CancellationToken cancellationToken)
    {
        using var over = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        // The timer of the system drops the fraction of a millisecond, and would end too early.
        await Task.WhenAny(woken, Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(limit.TotalMilliseconds)), time, over.Token)).ConfigureAwait(false);
        await over.CancelAsync().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }
}
