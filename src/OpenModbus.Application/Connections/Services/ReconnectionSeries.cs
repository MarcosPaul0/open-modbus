using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Connections;

/// <summary>
/// Which attempt comes next and when. It has no lock of its own:
/// <see cref="Reconnector"/> uses every member under its lock.
/// </summary>
internal sealed class ReconnectionSeries(DeviceSession session, TimeProvider time)
{
    private int _opened = session.Opened;
    private int _answered = session.Answered;
    private int _attempts;

    // Apart from the attempts, because one that the user asks for replaces a wait and may come without any.
    private int _waits;
    private long? _waitStart;
    private bool _isTrying;
    private bool _hasGivenUp;
    private ConnectionFailure _cause = ConnectionFailure.Other;
    private ConnectionFailure? _lastFailure;

    public ConnectionStatus Status { get; private set; } = new ConnectionStatus.Connected();

    public bool IsTrying => _isTrying;

    /// <summary>Works out the status again.</summary>
    /// <returns>How long until something changes by itself: zero when it is time to try, and null when nothing will.</returns>
    public TimeSpan? Look()
    {
        // A device that answered was really there, and so what comes now is another problem.
        if (session.Answered != _answered || (_hasGivenUp && session.Opened != _opened))
        {
            StartOver();
        }

        (_opened, _answered) = (session.Opened, session.Answered);
        if (session.IsConnected)
        {
            (_lastFailure, _waitStart, Status) = (null, null, new ConnectionStatus.Connected());
            return null;
        }

        _cause = session.Drop ?? _cause;
        if (_isTrying)
        {
            Status = new ConnectionStatus.Reconnecting(_cause, _lastFailure, _attempts, SecondsLeft: null);
            return null;
        }

        if (_attempts >= ReconnectionWaits.MaxAttempts)
        {
            _hasGivenUp = true;
            Status = new ConnectionStatus.Disconnected(_cause, _lastFailure ?? _cause, _attempts);
            return null;
        }

        if (_waitStart is null)
        {
            _waitStart = time.GetTimestamp();
            _waits++;
        }

        var left = ReconnectionWaits.Wait(_waits) - time.GetElapsedTime(_waitStart.Value);
        if (left <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        var seconds = (int)Math.Ceiling(left.TotalSeconds);
        Status = new ConnectionStatus.Reconnecting(_cause, _lastFailure, _attempts + 1, seconds);
        return left - TimeSpan.FromSeconds(seconds - 1);
    }

    public void BeginAttempt()
    {
        if (_hasGivenUp)
        {
            StartOver();
        }

        _attempts++;
        (_isTrying, _waitStart) = (true, null);
    }

    public void EndAttempt(ConnectionFailure? failure) => (_isTrying, _lastFailure) = (false, failure);

    private void StartOver() => (_attempts, _waits, _waitStart, _hasGivenUp, _lastFailure) = (0, 0, null, false, null);
}
