using OpenModbus.Application.Connections;
using OpenModbus.Application.Diagnostics;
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
    private readonly WakeSignal _signal;
    private readonly IErrorLog _log;

    private readonly Lock _gate = new();
    private readonly ObservedVariables _observed;
    private object? _counting;
    private IReadOnlyList<ReadInterval> _intervals = [];
    private CancellationTokenSource? _stop;
    private Task _loop = Task.CompletedTask;

    public VariableObserver(DeviceSession session, TimeProvider time, IErrorLog log)
    {
        (_session, _log, _signal, _observed) = (session, log, new(time), new(time));
        session.ConnectionChanged += OnConnectionChanged;
    }

    /// <summary>Some reading, or the summary, may be another one now. It may come from any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// The variables that an answer was about, or null when the status of any may be another one. It comes before
    /// <see cref="Changed"/>, on the thread that made the change.
    /// </summary>
    internal event EventHandler<IReadOnlyCollection<VariableId>?>? StatusesChanged;

    /// <summary>The request of the observation that made the connection drop, or null.</summary>
    public PlannedRequest? DroppedBy { get; private set; }

    /// <summary>Null while there is nothing to read, and until it is counted, which happens in the background.</summary>
    public ReadSummary? Summary { get; private set; }

    /// <summary>How busy the summary keeps the device, or null without a summary and until a request is answered.</summary>
    public EstimatedLoad? Load { get; private set; }

    /// <summary>What the variable gave last, or null while it waits for the first answer.</summary>
    public VariableReading? ReadingOf(VariableId id)
    {
        lock (_gate)
        {
            return _observed.ReadingOf(id);
        }
    }

    /// <summary>The reading together with what else is known, all of the same moment.</summary>
    public VariableStatus StatusOf(VariableId id)
    {
        lock (_gate)
        {
            return _observed.StatusOf(id);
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
            _observed.StartClock();
        }

        Update(connection);
        _stop = new();
        var token = _stop.Token;
        _loop = Task.Run(() => RunAsync(token), CancellationToken.None);
    }

    /// <summary>
    /// Goes on with other definitions. A value read with an old one does not survive a change of what is read.
    /// The alerts must change with it, so they are the only ones that call it.
    /// </summary>
    internal void Update(ConnectionProfile connection)
    {
        lock (_gate)
        {
            _observed.Update(connection);
        }

        TellAll();
    }

    /// <summary>Stops reading a variable, which keeps its last value.</summary>
    public void Pause(VariableId id) => SetPaused(id, isPaused: true);

    /// <summary>Reads a paused variable again, at once.</summary>
    public void Resume(VariableId id) => SetPaused(id, isPaused: false);

    /// <summary>Pauses everything that is observed. The connection stays open.</summary>
    public void PauseAll() => SetPaused(null, isPaused: true);

    public void ResumeAll() => SetPaused(null, isPaused: false);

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

    private void SetPaused(VariableId? only, bool isPaused)
    {
        lock (_gate)
        {
            _observed.SetPaused(only, isPaused);
        }

        TellAll();
    }

    /// <summary>Any status, the summary and what is due may be other ones now.</summary>
    private void TellAll()
    {
        Count();
        _signal.Wake();
        StatusesChanged?.Invoke(this, null);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Clear()
    {
        lock (_gate)
        {
            _observed.Clear();
            (DroppedBy, Summary, Load, _counting) = (null, null, null, null);
        }
    }

    /// <summary>Counts the requests outside the thread of the caller, which may be the one of the interface.</summary>
    private void Count()
    {
        lock (_gate)
        {
            if (_observed.IsIdle)
            {
                (Summary, Load, _counting) = (null, null, null);
                return;
            }

            var counting = _counting = new();
            var count = _observed.Counting();
            _ = Task.Run(() =>
            {
                var counted = count();
                lock (_gate)
                {
                    if (_counting != counting)
                    {
                        return;
                    }

                    (Summary, _intervals) = (counted.Summary, counted.Intervals);
                    Estimate();
                }

                Changed?.Invoke(this, EventArgs.Empty);
            });
        }
    }

    private void Estimate() => Load = Summary is not null && _observed.MeanTime is { } mean ? EstimatedLoad.Of(_intervals, mean) : null;

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                // Taken before the look, so that what happens between the two still wakes the wait.
                var woken = _signal.Next();
                var (batch, wait) = Look();
                if (batch is not null)
                {
                    await ReadAllAsync(batch, cancellationToken).ConfigureAwait(false);
                }
                else if (wait is { } time)
                {
                    await _signal.WaitAsync(woken, time, cancellationToken).ConfigureAwait(false);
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
            return _session.IsConnected ? _observed.Look() : (null, null);
        }
    }

    /// <summary>Reads everything of a batch, unless the connection drops or is another one.</summary>
    private async Task ReadAllAsync(Batch batch, CancellationToken cancellationToken)
    {
        object? plannedFor = null;
        Stack<PlannedRequest> requests = new();
        while (true)
        {
            lock (_gate)
            {
                if (!_observed.IsOpenFor(batch))
                {
                    // Everything is due again on the new connection.
                    return;
                }

                // Growing on a slow device would leave something without a reading for ever.
                var grew = batch.Grows;
                batch.Grows = Load is { Level: not LoadLevel.Impossible };
                var isLarger = batch.Grows && _observed.Grow(batch);
                if (isLarger || batch.Grows != grew || _observed.Revision != plannedFor)
                {
                    requests = new(_observed.Plan(batch).Reverse());
                    plannedFor = _observed.Revision;
                }

                if (requests.Count == 0)
                {
                    _observed.Schedule(batch);
                    return;
                }
            }

            var request = requests.Pop();
            var answer = await _session.ObserveAsync(request.Range, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var (outcome, took) = (answer?.Outcome, answer?.Time ?? TimeSpan.Zero);
            if (outcome is ReadOutcome.Values or ReadOutcome.DeviceException)
            {
                Measure(batch, took);
            }

            switch (outcome)
            {
                case ReadOutcome.Values(var items):
                    Keep(batch, request, variable => new VariableReading.Value(variable.Interpretation.Decode(request.ItemsOf(variable, items)), IsStale: !_session.IsConnected), took);
                    break;
                case ReadOutcome.DeviceException(var code) when _refusals.Contains(code) && request.Halves() is var (left, right):
                    lock (_gate)
                    {
                        // Both may be other ones since the request was sent, and then they start without divisions.
                        if (_observed.IsOpenFor(batch) && _observed.Revision == plannedFor)
                        {
                            _observed.Divide(right.Variables[0].Range);
                        }
                    }

                    requests.Push(right);
                    requests.Push(left);
                    Count();
                    break;
                case ReadOutcome.DeviceException(var code):
                    Keep(batch, request, _ => new VariableReading.Refused(code), took);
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

    private void Measure(Batch batch, TimeSpan took)
    {
        lock (_gate)
        {
            if (_observed.IsOpenFor(batch))
            {
                _observed.Measure(took);
                Estimate();
            }
        }
    }

    // The readings are made under the lock, so that a connection that drops meanwhile cannot leave them looking fresh.
    private void Keep(Batch batch, PlannedRequest request, Func<Variable, VariableReading> reading, TimeSpan took)
    {
        IReadOnlyList<LogEntry> entries;
        lock (_gate)
        {
            entries = _observed.Keep(batch, request, reading, took);
        }

        StatusesChanged?.Invoke(this, [.. request.Variables.Select(variable => variable.Id)]);
        Changed?.Invoke(this, EventArgs.Empty);
        foreach (var entry in entries)
        {
            _log.Write(entry);
        }
    }

    private void OnConnectionChanged(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            if (_session.IsConnected)
            {
                DroppedBy = null;
                _observed.Reopen();
                Estimate();
            }
            else
            {
                _observed.MarkStale();
            }
        }

        TellAll();
    }
}
