using System.Collections.Immutable;

namespace OpenModbus.Application.Alerts;

/// <summary>Everything that triggered since the application was opened, over every connection. It is only in memory.</summary>
public sealed class SessionAlerts
{
    private readonly Lock _gate = new();
    private ImmutableList<AlertEvent> _events = [];

    /// <summary>The list is another one now. It may come from any thread.</summary>
    public event EventHandler? Changed;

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

    internal void Add(AlertEvent alert)
    {
        lock (_gate)
        {
            _events = _events.Insert(0, alert);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
