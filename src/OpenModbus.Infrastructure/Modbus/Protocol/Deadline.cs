using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>
/// Ends an operation when the user cancels it or when its time is over, and tells which of the two happened.
/// FluentModbus ignores its own timeouts in asynchronous reads.
/// </summary>
internal sealed class Deadline : IDisposable
{
    private readonly CancellationTokenSource _time;
    private readonly CancellationTokenSource _either;
    private readonly CancellationToken _user;

    public Deadline(ResponseTimeout timeout, TimeProvider timeProvider, CancellationToken user)
        : this(TimeSpan.FromMilliseconds(timeout.Value), timeProvider, user)
    {
    }

    public Deadline(TimeSpan time, TimeProvider timeProvider, CancellationToken user)
    {
        _user = user;
        _time = new CancellationTokenSource(time, timeProvider);
        _either = CancellationTokenSource.CreateLinkedTokenSource(user, _time.Token);
    }

    public CancellationToken Token => _either.Token;

    public bool IsCancelledByUser => _user.IsCancellationRequested;

    public bool HasExpired => _time.IsCancellationRequested;

    public void Dispose()
    {
        _either.Dispose();
        _time.Dispose();
    }
}
