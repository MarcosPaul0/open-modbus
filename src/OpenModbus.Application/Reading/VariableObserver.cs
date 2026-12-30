using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Reading;

/// <summary>
/// Reads the observed variables of the open connection again and again, in the background, and keeps
/// what each one gave last. While the connection is dropped it waits until someone opens it again.
/// </summary>
public sealed class VariableObserver : IDisposable
{
    // Illegal data address, illegal data value and device failure. Only these may be about one of the addresses.
    private static readonly byte[] _refusals = [2, 3, 4];

    private readonly DeviceSession _session;
    private readonly TimeProvider _time;

    private readonly Lock _gate = new();
    private readonly Dictionary<VariableId, VariableReading> _readings = [];

    // Another object after each change of what is observed, so that a batch notices it.
    private Dictionary<VariableId, Question> _questions = [];
    private Grouping _grouping = Grouping.Default;
    private Divisions _divisions = Divisions.None;
    private Opening _opening = new(0);
    private object? _counting;
    private TaskCompletionSource _woken = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationTokenSource? _stop;
    private Task _loop = Task.CompletedTask;

    public VariableObserver(DeviceSession session, TimeProvider time)
    {
        (_session, _time) = (session, time);
        session.ConnectionChanged += OnConnectionChanged;
    }

    /// <summary>Some reading, or the summary, may be another one now. It may come from any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>The request of the observation that made the connection drop, or null.</summary>
    public PlannedRequest? DroppedBy { get; private set; }

    /// <summary>Null while nothing is observed, and until it is counted, which happens in the background.</summary>
    public ReadSummary? Summary { get; private set; }

    /// <summary>What the variable gave last, or null while it waits for the first answer.</summary>
    public VariableReading? ReadingOf(VariableId id)
    {
        lock (_gate)
        {
            return _readings.GetValueOrDefault(id);
        }
    }

    /// <summary>Starts with nothing read. The previous observation must have been stopped.</summary>
    public void Start(ConnectionProfile connection)
    {
        if (!_loop.IsCompleted)
        {
            throw new InvalidOperationException("The previous observation was not stopped.");
        }

        Clear();
        lock (_gate)
        {
            _opening = new(_time.GetTimestamp());
        }

        Update(connection);
        _stop = new();
        var token = _stop.Token;
        _loop = Task.Run(() => RunAsync(token), CancellationToken.None);
    }

    /// <summary>Goes on with other definitions. A value read with an old one does not survive a change of what is read.</summary>
    public void Update(ConnectionProfile connection)
    {
        lock (_gate)
        {
            var (previous, isSame) = (_questions, true);
            var now = _time.GetElapsedTime(_opening.Start);
            _questions = [];
            foreach (var variable in connection.Variables.Where(variable => variable.IsObserved))
            {
                var interval = variable.Interval ?? connection.Reading.Interval;
                if (previous.GetValueOrDefault(variable.Id) is { } asked && asked.Variable.ReadsTheSameAs(variable))
                {
                    asked.Variable = variable;
                    asked.Follow(interval, now);
                    _questions.Add(variable.Id, asked);
                }
                else
                {
                    isSame = false;
                    _questions.Add(variable.Id, new(variable, interval));
                    _readings.Remove(variable.Id);
                }
            }

            foreach (var id in _readings.Keys.Where(id => !_questions.ContainsKey(id)).ToList())
            {
                _readings.Remove(id);
            }

            _grouping = connection.Reading.Grouping;
            _divisions = isSame && _questions.Count == previous.Count ? _divisions : Divisions.None;
        }

        Count();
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
            _questions = [];
            _readings.Clear();
            (DroppedBy, Summary, _counting) = (null, null, null);
        }
    }

    /// <summary>Counts the requests outside the thread of the caller, which may be the one of the interface.</summary>
    private void Count()
    {
        lock (_gate)
        {
            if (_questions.Count == 0)
            {
                (Summary, _counting) = (null, null);
                return;
            }

            var counting = _counting = new();
            var (variables, grouping, divisions) = (_questions.Values.Select(question => question.Variable).ToList(), _grouping, _divisions);
            _ = Task.Run(() =>
            {
                var summary = new ReadSummary(variables.Count, ReadPlan.Build(variables, grouping, divisions).Count);
                lock (_gate)
                {
                    if (_counting != counting)
                    {
                        return;
                    }

                    Summary = summary;
                }

                Changed?.Invoke(this, EventArgs.Empty);
            });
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
                var (batch, wait) = Look();
                if (batch is not null)
                {
                    await ReadAllAsync(batch, cancellationToken).ConfigureAwait(false);
                }
                else if (wait is { } time)
                {
                    await WaitAsync(woken, time, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await woken.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The observation was stopped.
        }
    }

    /// <returns>What is due now or, when nothing is, how long until something is. Neither while there is nothing to wait for.</returns>
    private (Batch? Batch, TimeSpan? Wait) Look()
    {
        lock (_gate)
        {
            if (!_session.IsConnected || _questions.Count == 0)
            {
                return (null, null);
            }

            var now = _time.GetElapsedTime(_opening.Start);
            var due = _questions.Where(asked => asked.Value.Due <= now).ToDictionary();
            return due.Count > 0 ? (new(_opening, due), null) : (null, _questions.Values.Min(question => question.Due) - now);
        }
    }

    private async Task WaitAsync(Task woken, TimeSpan time, CancellationToken cancellationToken)
    {
        using var over = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        // The timer of the system drops the fraction of a millisecond, and would end too early.
        await Task.WhenAny(woken, Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(time.TotalMilliseconds)), _time, over.Token)).ConfigureAwait(false);
        await over.CancelAsync().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Reads everything of a batch once, unless the connection drops or is another one.</summary>
    private async Task ReadAllAsync(Batch batch, CancellationToken cancellationToken)
    {
        Dictionary<VariableId, Question>? plannedFor = null;
        Stack<PlannedRequest> requests = new();
        IEnumerable<VariableId> unread = batch.Asked.Keys;
        while (true)
        {
            lock (_gate)
            {
                if (_opening != batch.Opening)
                {
                    // Everything is due again on the new connection.
                    return;
                }

                if (_questions != plannedFor)
                {
                    // The user may have changed or removed some of it since it was planned.
                    var variables = unread.Where(id => IsCurrent(id, batch)).Select(id => batch.Asked[id].Variable).ToList();
                    requests = new(ReadPlan.Build(variables, _grouping, _divisions).Reverse());
                    plannedFor = _questions;
                }

                if (requests.Count == 0)
                {
                    Schedule(batch);
                    return;
                }
            }

            var request = requests.Pop();
            unread = requests.SelectMany(waiting => waiting.Variables).Select(variable => variable.Id);
            var outcome = await _session.ReadIfOpenAsync(request.Range, isUser: false, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            switch (outcome)
            {
                case ReadOutcome.Values(var items):
                    Keep(batch, request, variable => new VariableReading.Value(variable.Interpretation.Decode(request.ItemsOf(variable, items)), IsStale: !_session.IsConnected));
                    break;
                case ReadOutcome.DeviceException(var code) when _refusals.Contains(code) && request.Halves() is var (left, right):
                    lock (_gate)
                    {
                        // Both may be other ones since the request was sent, and then they start without divisions.
                        if (_opening == batch.Opening && _questions == plannedFor)
                        {
                            _divisions = _divisions.With(right.Variables[0].Range);
                        }
                    }

                    requests.Push(right);
                    requests.Push(left);
                    Count();
                    break;
                case ReadOutcome.DeviceException(var code):
                    Keep(batch, request, _ => new VariableReading.Refused(code));
                    break;
                case ReadOutcome.Failed:
                    lock (_gate)
                    {
                        // The user may have connected again already.
                        DroppedBy = _session.IsConnected ? null : request;
                    }

                    Changed?.Invoke(this, EventArgs.Empty);
                    return;
                default:
                    return;
            }
        }
    }

    /// <summary>Keeps an answer for each variable only if its question is still the one that the user wants answered.</summary>
    // The readings are made under the lock, so that a connection that drops meanwhile cannot leave them looking fresh.
    private void Keep(Batch batch, PlannedRequest request, Func<Variable, VariableReading> reading)
    {
        lock (_gate)
        {
            foreach (var variable in request.Variables.Where(variable => IsCurrent(variable.Id, batch)))
            {
                _readings[variable.Id] = reading(variable);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Says when what was just read is due again. The cycles that a slow device made impossible are skipped, and not made up for.</summary>
    private void Schedule(Batch batch)
    {
        var now = _time.GetElapsedTime(batch.Opening.Start);
        foreach (var (id, question) in batch.Asked)
        {
            if (IsCurrent(id, batch))
            {
                question.Due = question.Interval.NextAfter(now);
            }
        }
    }

    private bool IsCurrent(VariableId id, Batch batch) => _questions.GetValueOrDefault(id) == batch.Asked[id];

    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            if (_session.IsConnected)
            {
                DroppedBy = null;
                _opening = new(_time.GetTimestamp());
                _divisions = Divisions.None;
                foreach (var question in _questions.Values)
                {
                    question.Due = TimeSpan.Zero;
                }
            }
            else
            {
                foreach (var (id, reading) in _readings.ToList())
                {
                    _readings[id] = reading is VariableReading.Value value ? value with { IsStale = true } : reading;
                }
            }
        }

        Count();
        Wake();
        Changed?.Invoke(this, EventArgs.Empty);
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

    /// <summary>
    /// A variable that the user wants to follow. There is another object after each change of what is read. The definition
    /// is not enough: a change that was undone while a request ran would accept its answer, which is older than the change.
    /// </summary>
    private sealed class Question(Variable variable, ReadInterval interval)
    {
        public ReadInterval Interval { get; private set; } = interval;

        /// <summary>The current definition, which may have another name than the one that was asked.</summary>
        public Variable Variable { get; set; } = variable;

        /// <summary>When to read it, counted from the opening of the connection.</summary>
        public TimeSpan Due { get; set; }

        /// <summary>Goes on at another interval. What is due already stays due.</summary>
        public void Follow(ReadInterval interval, TimeSpan now)
        {
            if (interval != Interval)
            {
                Interval = interval;
                Due = Due <= now ? Due : interval.NextAfter(now);
            }
        }
    }

    /// <summary>One opening of the connection. The schedule of every variable counts from its start.</summary>
    private sealed class Opening(long start)
    {
        public long Start => start;
    }

    /// <summary>What was due at one moment. It is read completely before anything is read again.</summary>
    private sealed record Batch(Opening Opening, IReadOnlyDictionary<VariableId, Question> Asked);
}
