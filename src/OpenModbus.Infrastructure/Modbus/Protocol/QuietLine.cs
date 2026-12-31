using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>
/// Remembers the request that was given up on a serial port. Its answer may still arrive, and would pass
/// for the answer of another request with the same shape. It outlives the connection, because the device
/// does not know that the port was closed.
/// </summary>
internal sealed class QuietLine(TimeProvider timeProvider)
{
    private (UnitId Unit, ReadRange Range)? _givenUp;
    private TimeSpan _wait;
    private long _ended;
    private bool _isInDoubt;

    /// <summary>How long the line must still be left alone before a request. The same one may go at once, because a late answer is also its own.</summary>
    public TimeSpan LeftBefore(UnitId unit, ReadRange range) =>
        _givenUp is null || _givenUp == (unit, range) || Left <= TimeSpan.Zero ? TimeSpan.Zero : Left;

    /// <summary>A request has ended without its answer.</summary>
    public void GiveUp(UnitId unit, ReadRange range, ResponseTimeout timeout) =>
        (_givenUp, _wait, _ended) = ((unit, range), TimeSpan.FromMilliseconds(timeout.Value), timeProvider.GetTimestamp());

    /// <summary>A request goes now. When it repeats the one that was given up, the device may answer both, however long the first answer takes.</summary>
    public void Send(UnitId unit, ReadRange range) => _isInDoubt = _givenUp == (unit, range) && Left > TimeSpan.Zero;

    /// <summary>The request that was sent has its answer.</summary>
    public void Answer()
    {
        if (_isInDoubt)
        {
            _ended = timeProvider.GetTimestamp();
        }
        else
        {
            _givenUp = null;
        }
    }

    private TimeSpan Left => _wait - timeProvider.GetElapsedTime(_ended);
}
