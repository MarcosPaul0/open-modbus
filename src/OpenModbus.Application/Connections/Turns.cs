namespace OpenModbus.Application.Connections;

/// <summary>
/// Lets one operation reach the device at a time. The ones that the user asked for go before
/// the ones that repeat by themselves, and otherwise the oldest goes first.
/// </summary>
internal sealed class Turns
{
    private readonly Lock _gate = new();
    private readonly Queue<TaskCompletionSource> _users = new();
    private readonly Queue<TaskCompletionSource> _others = new();

    public bool IsTaken { get; private set; }

    /// <summary>Waits for a turn, which lasts until the result is disposed. A cancelled wait gives up its place.</summary>
    public async Task<IDisposable> EnterAsync(bool isUser, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        TaskCompletionSource turn;
        lock (_gate)
        {
            if (!IsTaken)
            {
                IsTaken = true;
                return new Turn(this);
            }

            turn = new(TaskCreationOptions.RunContinuationsAsynchronously);
            (isUser ? _users : _others).Enqueue(turn);
        }

        using (cancellationToken.Register(() => turn.TrySetCanceled(cancellationToken)))
        {
            await turn.Task.ConfigureAwait(false);
        }

        return new Turn(this);
    }

    private void Leave()
    {
        lock (_gate)
        {
            while (_users.TryDequeue(out var next) || _others.TryDequeue(out next))
            {
                // It fails for a wait that was cancelled.
                if (next.TrySetResult())
                {
                    return;
                }
            }

            IsTaken = false;
        }
    }

    private sealed class Turn(Turns turns) : IDisposable
    {
        private int _isOver;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isOver, 1) == 0)
            {
                turns.Leave();
            }
        }
    }
}
