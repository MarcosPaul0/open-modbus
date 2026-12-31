using OpenModbus.Application.Connections;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Alerts;

/// <summary>Follows the communication with the open connection. It has no lock of its own: <see cref="AlertEngine"/> uses it under its lock.</summary>
/// <param name="look">Called when a loss may have lasted long enough, from any thread and under no lock.</param>
internal sealed class CommunicationMonitor(DeviceSession session, TimeProvider time, Action look) : IDisposable
{
    private CommunicationWatch? _watch;

    // Apart from the watch, because an alert that changes during a loss still counts from its beginning.
    private (TimeSpan Since, ConnectionFailure Reason)? _loss;
    private ITimer? _timer;

    public AlertState State => _watch?.State ?? AlertState.Disabled;

    /// <summary>Goes on with this version of the alert. One that changed starts over, and a disabled one tells nothing.</summary>
    public void Follow(CommunicationAlert alert)
    {
        if (_watch?.Alert.EvaluatesTheSameAs(alert) == true)
        {
            return;
        }

        _watch = alert.IsEnabled ? new(alert) : null;
        if (_loss is var (since, _))
        {
            _watch?.Lose(since);
        }
    }

    /// <summary>Looks at the connection.</summary>
    /// <returns>What triggers, or null.</returns>
    public AlertCause? Look(ConnectionSettings settings, TimeSpan now)
    {
        // A connection that the user closed has no reason.
        if (session is { IsConnected: false, Drop: { } reason })
        {
            _loss ??= (now, reason);
            _watch?.Lose(_loss.Value.Since);
        }

        var isLost = _watch?.Look(now, session.IsConnected) == true;
        LookAgain(now);
        return isLost ? new AlertCause.Loss(_loss!.Value.Reason, settings, now - _loss.Value.Since) : null;
    }

    /// <summary>The device answered.</summary>
    /// <returns>What triggers, or null.</returns>
    public AlertCause? Answer(ConnectionSettings settings, TimeSpan now)
    {
        var (loss, isBack) = (_loss, _watch?.Answer() == true);
        _loss = null;
        LookAgain(now);
        return isBack ? new AlertCause.Return(loss!.Value.Reason, settings, now - loss.Value.Since) : null;
    }

    /// <summary>Forgets everything.</summary>
    public void Dispose()
    {
        _timer?.Dispose();
        (_watch, _loss, _timer) = (null, null, null);
    }

    // One that comes too early or too late finds nothing to tell, and the look sets another where it is needed.
    private void LookAgain(TimeSpan now)
    {
        _timer?.Dispose();
        _timer = _watch?.Due is { } due && due > now ? time.CreateTimer(_ => look(), null, due - now, Timeout.InfiniteTimeSpan) : null;
    }
}
