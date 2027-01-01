namespace OpenModbus.Desktop.Interaction;

/// <summary>The changes that a screen makes, one after the other, so that each one starts from what the previous one stored.</summary>
internal sealed class ChangeQueue
{
    private Task _last = Task.CompletedTask;

    public bool IsIdle => _last.IsCompleted;

    public Task RunAsync(Func<Task> change)
    {
        return _last = RunAfterAsync(_last);

        async Task RunAfterAsync(Task previous)
        {
            await previous;
            await change();
        }
    }

    /// <summary>Ends when nothing is being written, also what was asked for during the wait.</summary>
    public async Task WhenIdleAsync()
    {
        while (!_last.IsCompleted)
        {
            await _last;
        }
    }
}
