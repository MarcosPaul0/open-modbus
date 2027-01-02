namespace OpenModbus.Domain.Alerts;

/// <summary>What an enabled communication alert remembers, so that it tells each loss once, and its end only after it.</summary>
public sealed class CommunicationWatch(CommunicationAlert alert)
{
    private readonly TimeSpan _timeInCondition = TimeSpan.FromSeconds(alert.Timing.SecondsInCondition);
    private TimeSpan? _since;
    private bool _isLost;

    public CommunicationAlert Alert => alert;

    public AlertState State => _isLost ? AlertState.Active : _since is null ? AlertState.Normal : AlertState.Waiting;

    /// <summary>When a loss that did not last long enough yet will have, or null.</summary>
    public TimeSpan? Due => _isLost ? null : _since + _timeInCondition;

    /// <summary>The connection dropped. A device that did not answer since the drop before is still gone since then.</summary>
    /// <param name="since">When it did, on a clock that only grows.</param>
    public void Lose(TimeSpan since) => _since ??= since;

    /// <summary>Whether a loss triggers now. It does so only while no connection is open, because an open one may still answer.</summary>
    public bool Look(TimeSpan now, bool isOpen)
    {
        if (_isLost || isOpen || !(now >= Due))
        {
            return false;
        }

        _isLost = true;
        return alert.News != CommunicationNews.Return;
    }

    /// <summary>The device answered.</summary>
    /// <returns>Whether a return triggers, which takes a loss that lasted long enough.</returns>
    public bool Answer()
    {
        var isBack = _isLost;
        (_since, _isLost) = (null, false);
        return isBack && alert.News != CommunicationNews.Loss;
    }
}
