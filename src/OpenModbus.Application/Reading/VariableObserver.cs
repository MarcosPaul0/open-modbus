using OpenModbus.Application.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Reading;

/// <summary>
/// Reads the observed variables of the open connection again and again, in the background, and keeps
/// what each one gave last. While the connection is dropped it waits until someone opens it again.
/// </summary>
public sealed class VariableObserver : IDisposable
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly DeviceSession _session;
    private readonly TimeProvider _time;

    private readonly Lock _gate = new();
    private readonly Dictionary<VariableId, VariableReading> _readings = [];
    private IReadOnlyList<Question> _observed = [];
    private TaskCompletionSource _woken = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationTokenSource? _stop;
    private Task _loop = Task.CompletedTask;

    public VariableObserver(DeviceSession session, TimeProvider time)
    {
        (_session, _time) = (session, time);
        session.ConnectionChanged += OnConnectionChanged;
    }

    /// <summary>Some reading may be another one now. It may come from any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>The variable whose own request made the connection drop, or null.</summary>
    public Variable? DroppedBy { get; private set; }

    /// <summary>What the variable gave last, or null while it waits for the first answer.</summary>
    public VariableReading? ReadingOf(VariableId id)
    {
        lock (_gate)
        {
            return _readings.GetValueOrDefault(id);
        }
    }

    /// <summary>Starts with nothing read. The previous observation must have been stopped.</summary>
    public void Start(IReadOnlyList<Variable> variables)
    {
        if (!_loop.IsCompleted)
        {
            throw new InvalidOperationException("The previous observation was not stopped.");
        }

        Clear();
        Update(variables);
        _stop = new();
        var token = _stop.Token;
        _loop = Task.Run(() => RunAsync(token), CancellationToken.None);
    }

    /// <summary>Goes on with other definitions. A value read with an old one does not survive a change of what is read.</summary>
    public void Update(IReadOnlyList<Variable> variables)
    {
        lock (_gate)
        {
            var previous = _observed.ToDictionary(question => question.Variable.Id);
            _observed = [.. variables.Where(variable => variable.IsObserved).Select(variable =>
                previous.GetValueOrDefault(variable.Id) is { } asked && asked.Variable.ReadsTheSameAs(variable)
                    ? asked with { Variable = variable }
                    : new Question(variable, new()))];
            var kept = _observed.Where(question => previous.GetValueOrDefault(question.Variable.Id)?.Version == question.Version).Select(question => question.Variable.Id).ToHashSet();
            foreach (var id in _readings.Keys.Where(id => !kept.Contains(id)).ToList())
            {
                _readings.Remove(id);
            }
        }

        Wake();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Stops reading and forgets every value.</summary>
    public async Task StopAsync()
    {
        _stop?.Cancel();
        await _loop.ConfigureAwait(false);
        _stop?.Dispose();
        _stop = null;
        Clear();
    }

    public void Dispose()
    {
        _session.ConnectionChanged -= OnConnectionChanged;
        _stop?.Cancel();
    }

    private void Clear()
    {
        lock (_gate)
        {
            _observed = [];
            _readings.Clear();
            DroppedBy = null;
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                // Taken before the look, so that what happens between the two still wakes the wait.
                var woken = Woken();
                var ids = ObservedIds();
                if (!_session.IsConnected || ids.Count == 0)
                {
                    await woken.WaitAsync(cancellationToken).ConfigureAwait(false);
                    continue;
                }

                var start = _time.GetTimestamp();
                if (await ReadAllAsync(ids, cancellationToken).ConfigureAwait(false))
                {
                    // The cycles that a slow device made impossible are skipped, and not made up for.
                    var late = _time.GetElapsedTime(start).Ticks % Interval.Ticks;
                    await Task.Delay(Interval - TimeSpan.FromTicks(late), _time, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The observation was stopped.
        }
    }

    /// <returns>Whether the connection is still there.</returns>
    private async Task<bool> ReadAllAsync(IReadOnlyList<VariableId> ids, CancellationToken cancellationToken)
    {
        foreach (var id in ids)
        {
            // The user may have changed or removed it since the cycle started.
            if (Current(id) is not { } question)
            {
                continue;
            }

            var variable = question.Variable;
            var outcome = await _session.ReadIfOpenAsync(variable.Range, isUser: false, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            switch (outcome)
            {
                case ReadOutcome.Values(var items):
                    var value = variable.Interpretation.Decode(items);
                    Keep(question, () => new VariableReading.Value(value, IsStale: !_session.IsConnected));
                    break;
                case ReadOutcome.DeviceException(var code):
                    Keep(question, () => new VariableReading.Refused(code));
                    break;
                case ReadOutcome.Failed:
                    lock (_gate)
                    {
                        // The user may have connected again already.
                        DroppedBy = _session.IsConnected ? null : variable;
                    }

                    Changed?.Invoke(this, EventArgs.Empty);
                    return false;
                default:
                    return false;
            }
        }

        return true;
    }

    /// <summary>Keeps an answer only if the question is still the one that the user wants answered.</summary>
    // The reading is made under the lock, so that a connection that drops meanwhile cannot leave it looking fresh.
    private void Keep(Question asked, Func<VariableReading> reading)
    {
        lock (_gate)
        {
            if (Current(asked.Variable.Id)?.Version != asked.Version)
            {
                return;
            }

            _readings[asked.Variable.Id] = reading();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            if (_session.IsConnected)
            {
                DroppedBy = null;
            }
            else
            {
                foreach (var (id, reading) in _readings.ToList())
                {
                    _readings[id] = reading is VariableReading.Value value ? value with { IsStale = true } : reading;
                }
            }
        }

        Wake();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private Question? Current(VariableId id)
    {
        lock (_gate)
        {
            return _observed.FirstOrDefault(question => question.Variable.Id == id);
        }
    }

    private List<VariableId> ObservedIds()
    {
        lock (_gate)
        {
            return [.. _observed.Select(question => question.Variable.Id)];
        }
    }

    private Task Woken()
    {
        lock (_gate)
        {
            return _woken.Task;
        }
    }

    private void Wake()
    {
        lock (_gate)
        {
            _woken.TrySetResult();
            _woken = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <param name="Version">
    /// Another object after each change of what is read. The definition is not enough: a change that was
    /// undone while a request ran would accept its answer, which is older than the change.
    /// </param>
    private sealed record Question(Variable Variable, object Version);
}
