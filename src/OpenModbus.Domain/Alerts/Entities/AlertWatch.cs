using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Alerts;

/// <summary>What one enabled alert remembers from one evaluation to the next, so that it triggers once per occurrence.</summary>
public sealed class AlertWatch(AlertRule rule)
{
    // By its place, because one alert may have two equal conditions. A value that is not current changes nothing here.
    private readonly bool[][] _wasTrue = [.. rule.Groups.Select(group => new bool[group.Conditions.Count])];
    private readonly TimeSpan _timeInCondition = TimeSpan.FromSeconds(rule.Timing.SecondsInCondition);
    private bool _hasTriggered;

    // What an alert on any change compares with, and the other value that did not remain for long enough yet.
    private VariableValue? _reference;
    private VariableValue? _pending;

    // Since when the result is true, or since when the other value is there.
    private TimeSpan? _since;

    public AlertRule Rule => rule;

    /// <summary>What the alert is doing. An unknown result leaves it as it was.</summary>
    public AlertState State { get; private set; } = AlertState.Waiting;

    /// <summary>What the last evaluation found, in the shape of the groups.</summary>
    public IReadOnlyList<IReadOnlyList<ConditionResult>> Results { get; private set; } = [];

    /// <summary>Evaluates the alert with the values of now.</summary>
    /// <param name="read">Gives the value of a variable, or null when it has none that is current.</param>
    /// <param name="now">A time that only grows, from any origin.</param>
    /// <returns>Whether the alert triggers.</returns>
    public bool Look(Func<VariableId, CurrentValue?> read, TimeSpan now)
    {
        if (rule.IsAnyChange)
        {
            return LookForChange(rule.Groups[0].Conditions[0], read(rule.Variables[0]), now);
        }

        // Two conditions on one variable must see the same value.
        var values = rule.Variables.ToDictionary(variable => variable, read);
        Results = [.. rule.Groups.Zip(_wasTrue, (group, wasTrue) => (IReadOnlyList<ConditionResult>)[.. group.Conditions.Select((condition, place) => Judge(condition, values[condition.Variable], ref wasTrue[place]))])];
        var result = Join(rule.Joined, rule.Groups.Zip(Results, (group, results) => Join(group.Joined, results.Select(found => found.IsTrue))));

        // While it is unknown, what was known before still holds.
        var triggers = Lasts(result == true, now) && !_hasTriggered;
        _hasTriggered = triggers || (_hasTriggered && result != false);
        State = result switch
        {
            null => State,
            false => AlertState.Normal,
            true => _hasTriggered ? AlertState.Active : AlertState.Waiting,
        };
        return triggers;
    }

    /// <summary>The first value is the reference, and each other one that remains takes its place.</summary>
    private bool LookForChange(AlertCondition condition, CurrentValue? value, TimeSpan now)
    {
        _reference ??= value?.Value;
        var other = value?.Value == _reference ? null : value?.Value;
        if (other != _pending)
        {
            (_pending, _since) = (other, null);
        }

        var triggers = Lasts(other is not null, now);
        if (triggers)
        {
            (_reference, _pending, _since) = (other, null, null);
        }

        // A change is over as soon as it is told, so this alert is never active.
        State = value is null ? State : _pending is null ? AlertState.Normal : AlertState.Waiting;
        Results = [[new(condition, value, value is null ? null : triggers)]];
        return triggers;
    }

    /// <summary>Whether something is true for as long as the alert asks for. Any interruption starts the count over.</summary>
    private bool Lasts(bool isTrue, TimeSpan now)
    {
        _since = isTrue ? _since ?? now : null;
        return now - _since >= _timeInCondition;
    }

    private static ConditionResult Judge(AlertCondition condition, CurrentValue? value, ref bool wasTrue)
    {
        if (value is null)
        {
            return new(condition, null, null);
        }

        wasTrue = condition.Comparison.Evaluate(value, wasTrue);
        return new(condition, value, wasTrue);
    }

    // On values that may be unknown, these operators are the logic of three values.
    private static bool? Join(Joining joined, IEnumerable<bool?> results) =>
        joined == Joining.All ? results.Aggregate((all, one) => all & one) : results.Aggregate((any, one) => any | one);
}
