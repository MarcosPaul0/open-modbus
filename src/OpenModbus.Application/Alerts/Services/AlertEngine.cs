using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Alerts;

/// <summary>
/// Evaluates the alerts of the open connection after each answer of the observation, on the thread that brought it,
/// and the one about the communication when the connection drops or answers again. What triggers goes to the list
/// of the session. The observation does not know that alerts exist.
/// </summary>
/// <remarks>Its lock is always taken before the ones of the observation and of the list, which never call it while they hold theirs.</remarks>
public sealed class AlertEngine : IDisposable
{
    private readonly DeviceSession _device;
    private readonly VariableObserver _observer;
    private readonly SessionAlerts _session;
    private readonly TimeProvider _time;
    private readonly long _origin;
    private readonly CommunicationMonitor _communication;
    private readonly Lock _gate = new();

    // When each alert, or the connection of a communication alert, called the user last. It is apart from what the
    // alerts remember, because one that starts over must not call the user sooner.
    private readonly Dictionary<object, TimeSpan> _notified = [];
    private ConnectionProfile? _connection;
    private Dictionary<VariableId, Variable> _variables = [];
    private IReadOnlyList<AlertWatch> _watches = [];
    private ILookup<VariableId, AlertWatch> _watchesOf = NoWatch();

    public AlertEngine(DeviceSession device, VariableObserver observer, SessionAlerts session, TimeProvider time)
    {
        (_device, _observer, _session, _time, _origin) = (device, observer, session, time, time.GetTimestamp());
        _communication = new(device, time, LookAtCommunication);
        observer.StatusesChanged += OnStatusesChanged;
        device.ConnectionChanged += OnConnectionChanged;
        device.Answering += OnAnswering;
    }

    /// <summary>Starts over with the alerts of a connection that was just opened. The observation must start after it.</summary>
    public void Start(ConnectionProfile connection)
    {
        lock (_gate)
        {
            Forget();
            Follow(connection);
        }

        // It may have dropped since it was opened.
        LookAtCommunication();
    }

    /// <summary>
    /// Goes on with other definitions, also in the observation. An alert starts over when it changed or when what one
    /// of its variables reads did. Any other keeps what it remembers.
    /// </summary>
    public void Update(ConnectionProfile connection)
    {
        // No value of a new definition may be judged by an old alert, nor the contrary.
        lock (_gate)
        {
            if (_connection is not null)
            {
                Follow(connection);
            }

            // It answers with a change of every status, and that evaluates everything.
            _observer.Update(connection);
        }

        LookAtCommunication();
    }

    /// <summary>Evaluates nothing more, and forgets what the alerts remember.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            Forget();
        }
    }

    public void Dispose()
    {
        _observer.StatusesChanged -= OnStatusesChanged;
        _device.ConnectionChanged -= OnConnectionChanged;
        _device.Answering -= OnAnswering;
        Stop();
    }

    private static ILookup<VariableId, AlertWatch> NoWatch() => Array.Empty<AlertWatch>().ToLookup(_ => VariableId.New());

    private void Forget()
    {
        (_connection, _variables, _watches, _watchesOf) = (null, [], [], NoWatch());
        _communication.Dispose();
    }

    private void Follow(ConnectionProfile connection)
    {
        var (variables, previous) = (connection.Variables.ToDictionary(variable => variable.Id), _connection is null ? [] : _watches);
        _watches =
        [
            .. connection.Alerts.Where(alert => alert.IsEnabled).Select(alert =>
                previous.FirstOrDefault(watch => watch.Rule == alert && alert.Variables.All(id => _variables.GetValueOrDefault(id)?.ReadsTheSameAs(variables[id]) == true))
                ?? new AlertWatch(alert)),
        ];
        _watchesOf = _watches.SelectMany(watch => watch.Rule.Variables, (watch, id) => (Watch: watch, Variable: id)).ToLookup(pair => pair.Variable, pair => pair.Watch);
        (_connection, _variables) = (connection, variables);
        _communication.Follow(connection.Communication);
    }

    /// <param name="changed">The variables that may have another status, or null when any may.</param>
    private void OnStatusesChanged(object? sender, IReadOnlyCollection<VariableId>? changed)
    {
        lock (_gate)
        {
            // Read here, so that a pause that came meanwhile hides the value that it should hide.
            Dictionary<VariableId, VariableStatus> statuses = [];
            var now = Now();
            foreach (var watch in changed is null ? _watches : [.. changed.SelectMany(id => _watchesOf[id]).Distinct()])
            {
                foreach (var id in watch.Rule.Variables)
                {
                    statuses.TryAdd(id, _observer.StatusOf(id));
                }

                if (watch.Look(id => CurrentOf(id, statuses[id]), now))
                {
                    _session.Add(EventOf(watch, watch.Rule.Variables.Select(id => statuses[id]), Deliver(watch.Rule.Id, watch.Rule.Timing, now)));
                }
            }
        }
    }

    private void OnConnectionChanged(object? sender, EventArgs e) => LookAtCommunication();

    private void OnAnswering(object? sender, EventArgs e) => TellCommunication(_communication.Answer);

    private void LookAtCommunication() => TellCommunication(_communication.Look);

    private void TellCommunication(Func<ConnectionSettings, TimeSpan, AlertCause?> look)
    {
        lock (_gate)
        {
            var now = Now();
            if (_connection is { } connection && look(connection.Settings, now) is { } cause)
            {
                _session.Add(new(_time.GetUtcNow(), null, connection.Name.Value, Deliver(connection.Id, connection.Communication.Timing, now), cause));
            }
        }
    }

    private TimeSpan Now() => _time.GetElapsedTime(_origin);

    private CurrentValue? CurrentOf(VariableId id, VariableStatus status) =>
        status is { IsPaused: false, Reading: VariableReading.Value { IsStale: false } value }
            ? new(value.Read, (_variables[id].Interpretation as Interpretation.Number)?.Display)
            : null;

    private Delivery Deliver(object alert, AlertTiming timing, TimeSpan now)
    {
        if (_notified.TryGetValue(alert, out var last) && now - last < TimeSpan.FromSeconds(timing.SecondsBetween))
        {
            return Delivery.TooSoon;
        }

        _notified[alert] = now;
        return Delivery.Notified;
    }

    private AlertEvent EventOf(AlertWatch watch, IEnumerable<VariableStatus> statuses, Delivery delivery)
    {
        var at = statuses.Where(status => status is { IsPaused: false, Reading: VariableReading.Value { IsStale: false } }).Max(status => status.ReadAt);
        var groups = watch.Rule.Groups.Zip(watch.Results, (group, results) => new GroupSnapshot(group.Joined, [.. results.Select(SnapshotOf)]));
        return new(at!.Value, watch.Rule.Name.Value, _connection!.Name.Value, delivery, new AlertCause.Conditions(watch.Rule.Joined, [.. groups]));
    }

    private ConditionSnapshot SnapshotOf(ConditionResult found) =>
        new(_variables[found.Condition.Variable].Name.Value, found.Condition.Comparison, found.Value?.Value, found.Value?.Display, found.IsTrue);
}
