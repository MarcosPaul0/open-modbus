using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Reading;

/// <summary>
/// What is observed, when each variable is due and what it gave last. It has no lock of its own:
/// <see cref="VariableObserver"/> uses every member under its lock.
/// </summary>
internal sealed class ObservedVariables(TimeProvider time)
{
    private readonly Dictionary<VariableId, VariableReading> _readings = [];
    private readonly Dictionary<VariableId, DateTimeOffset> _readAt = [];

    // Another object after each change of what is observed, so that a batch notices it.
    private Dictionary<VariableId, Question> _questions = [];
    private Grouping _grouping = Grouping.Default;
    private Divisions _divisions = Divisions.None;
    private Opening _opening = new(0);

    /// <summary>Whether nothing is observed, or everything is paused.</summary>
    public bool IsIdle => _questions.Values.All(question => question.IsPaused);

    /// <summary>Another object after each change of what is observed.</summary>
    public object Revision => _questions;

    private TimeSpan Now => time.GetElapsedTime(_opening.Start);

    public VariableReading? ReadingOf(VariableId id) => _readings.GetValueOrDefault(id);

    public VariableStatus StatusOf(VariableId id) => new(ReadingOf(id), _readAt.TryGetValue(id, out var at) ? at : null, _questions.GetValueOrDefault(id)?.IsPaused == true);

    public void Clear()
    {
        _questions = [];
        _readings.Clear();
        _readAt.Clear();
    }

    /// <summary>Counts the schedule from now on.</summary>
    public void StartClock() => _opening = new(time.GetTimestamp());

    /// <summary>Goes on with other definitions. A value read with an old one does not survive a change of what is read.</summary>
    public void Update(ConnectionProfile connection)
    {
        var (previous, isSame) = (_questions, true);
        var now = Now;
        _questions = [];
        foreach (var variable in connection.Variables.Where(variable => variable.IsObserved))
        {
            var interval = variable.Interval ?? connection.Reading.Interval;
            var asked = previous.GetValueOrDefault(variable.Id);
            if (asked?.Variable.ReadsTheSameAs(variable) == true)
            {
                asked.Variable = variable;
                asked.Follow(interval, now);
                _questions.Add(variable.Id, asked);
            }
            else
            {
                isSame = false;
                _questions.Add(variable.Id, new(variable, interval, isPaused: asked?.IsPaused == true));
                Forget(variable.Id);
            }
        }

        foreach (var id in _readings.Keys.Where(id => !_questions.ContainsKey(id)).ToList())
        {
            Forget(id);
        }

        _grouping = connection.Reading.Grouping;
        _divisions = isSame && _questions.Count == previous.Count ? _divisions : Divisions.None;
    }

    /// <summary>Stops reading some variables, or reads them again at once. The others stay as they are.</summary>
    /// <param name="only">One variable, or null for all of them.</param>
    public void SetPaused(VariableId? only, bool isPaused)
    {
        Dictionary<VariableId, Question> questions = [];
        foreach (var (id, question) in _questions)
        {
            var changes = question.IsPaused != isPaused && (only is null || id == only);
            questions.Add(id, changes ? new(question.Variable, question.Interval, isPaused) : question);
            if (changes && !isPaused)
            {
                // It may be from hours ago.
                MarkStale(id);
            }
        }

        _questions = questions;
    }

    /// <summary>The connection opened again: everything is due, and no request was refused yet.</summary>
    public void Reopen()
    {
        StartClock();
        _divisions = Divisions.None;
        foreach (var question in _questions.Values)
        {
            question.Due = TimeSpan.Zero;
        }
    }

    /// <summary>The connection dropped: the values stay, but they are old.</summary>
    public void MarkStale()
    {
        foreach (var id in _readings.Keys.ToList())
        {
            MarkStale(id);
        }
    }

    /// <returns>What is due now or, when nothing is, how long until something is. Neither while there is nothing to read.</returns>
    public (Batch? Batch, TimeSpan? Wait) Look()
    {
        if (IsIdle)
        {
            return (null, null);
        }

        var now = Now;
        var active = _questions.Where(asked => !asked.Value.IsPaused);
        var due = active.Where(asked => asked.Value.Due <= now).ToDictionary();
        return due.Count > 0 ? (new(_opening, due), null) : (null, active.Min(asked => asked.Value.Due) - now);
    }

    /// <summary>Whether the connection is still the one that the batch was taken from.</summary>
    public bool IsOpenFor(Batch batch) => _opening == batch.Opening;

    /// <summary>The requests for what is left of a batch. The user may have changed or removed some of it since it was taken.</summary>
    public IReadOnlyList<PlannedRequest> Plan(Batch batch, IEnumerable<VariableId> unread) =>
        ReadPlan.Build([.. unread.Where(id => IsCurrent(id, batch)).Select(id => batch.Asked[id].Variable)], _grouping, _divisions);

    /// <summary>What counts the requests of everything that is read now, later and without the lock.</summary>
    public Func<ReadSummary> Counting()
    {
        var (variables, grouping, divisions) = (_questions.Values.Where(question => !question.IsPaused).Select(question => question.Variable).ToList(), _grouping, _divisions);
        return () => new(variables.Count, ReadPlan.Build(variables, grouping, divisions).Count);
    }

    /// <summary>Remembers where a refused request was divided.</summary>
    public void Divide(ReadRange before) => _divisions = _divisions.With(before);

    /// <summary>Keeps an answer for each variable only if its question is still the one that the user wants answered.</summary>
    public void Keep(Batch batch, PlannedRequest request, Func<Variable, VariableReading> reading)
    {
        foreach (var variable in request.Variables.Where(variable => IsCurrent(variable.Id, batch)))
        {
            _readings[variable.Id] = reading(variable);
            if (_readings[variable.Id] is VariableReading.Value)
            {
                _readAt[variable.Id] = time.GetUtcNow();
            }
        }
    }

    /// <summary>Says when what was just read is due again. The cycles that a slow device made impossible are skipped, and not made up for.</summary>
    public void Schedule(Batch batch)
    {
        var now = time.GetElapsedTime(batch.Opening.Start);
        foreach (var (id, question) in batch.Asked)
        {
            if (IsCurrent(id, batch))
            {
                question.Due = question.Interval.NextAfter(now);
            }
        }
    }

    private void MarkStale(VariableId id)
    {
        if (_readings.GetValueOrDefault(id) is VariableReading.Value value)
        {
            _readings[id] = value with { IsStale = true };
        }
    }

    private void Forget(VariableId id)
    {
        _readings.Remove(id);
        _readAt.Remove(id);
    }

    private bool IsCurrent(VariableId id, Batch batch) => _questions.GetValueOrDefault(id) == batch.Asked[id];
}
