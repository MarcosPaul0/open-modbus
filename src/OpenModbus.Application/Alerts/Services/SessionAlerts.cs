using System.Collections.Immutable;

namespace OpenModbus.Application.Alerts;

/// <summary>What triggered since the application was opened, over every connection. It is only in memory.</summary>
public sealed class SessionAlerts
{
    /// <summary>How many events are kept. The oldest one leaves for the next.</summary>
    public const int Capacity = 1000;

    private readonly Lock _gate = new();
    private ImmutableList<AlertEvent> _events = [];
    private int _unseen;
    private bool _isWatched;

    /// <summary>The list, or how many were not seen, is another one now. It may come from any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Something triggered. It comes before <see cref="Changed"/>, on the thread that evaluates the alerts, which must
    /// not wait for the one that hears of it.
    /// </summary>
    internal event EventHandler<AlertEvent>? Added;

    /// <summary>The newest first. Each change makes another list.</summary>
    public IReadOnlyList<AlertEvent> Events
    {
        get
        {
            lock (_gate)
            {
                return _events;
            }
        }
    }

    /// <summary>How many events called the user since the list was last on screen.</summary>
    public int Unseen
    {
        get
        {
            lock (_gate)
            {
                return _unseen;
            }
        }
    }

    /// <summary>Tells whether the list is on screen, where the user sees every event.</summary>
    public void Watch(bool isWatched)
    {
        lock (_gate)
        {
            _isWatched = isWatched;
            if (!isWatched || _unseen == 0)
            {
                return;
            }

            _unseen = 0;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Empties the list. The alerts do not know it, so none triggers because of it.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            (_events, _unseen) = ([], 0);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void Add(AlertEvent alert)
    {
        lock (_gate)
        {
            var kept = _events.Count == Capacity ? _events.RemoveAt(Capacity - 1) : _events;
            _events = kept.Insert(0, alert);
            _unseen += alert.Delivery == Delivery.Notified && !_isWatched ? 1 : 0;
        }

        Added?.Invoke(this, alert);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
