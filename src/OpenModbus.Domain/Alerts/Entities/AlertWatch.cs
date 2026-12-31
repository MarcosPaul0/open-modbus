using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Alerts;

/// <summary>What one enabled alert remembers from one evaluation to the next, so that it triggers once per occurrence.</summary>
public sealed class AlertWatch(AlertRule rule)
{
    // By its place, because one alert may have two equal conditions. A value that is not current changes nothing here.
    private readonly bool[][] _wasTrue = [.. rule.Groups.Select(group => new bool[group.Conditions.Count])];
    private bool _hasTriggered;
    private VariableValue? _reference;

    public AlertRule Rule => rule;

    /// <summary>What the last evaluation found, in the shape of the groups.</summary>
    public IReadOnlyList<IReadOnlyList<ConditionResult>> Results { get; private set; } = [];

    /// <summary>Evaluates the alert with the values of now.</summary>
    /// <param name="read">Gives the value of a variable, or null when it has none that is current.</param>
    /// <returns>Whether the alert triggers.</returns>
    public bool Look(Func<VariableId, CurrentValue?> read)
    {
        if (rule.IsAnyChange)
        {
            return LookForChange(rule.Groups[0].Conditions[0], read(rule.Variables[0]));
        }

        // Two conditions on one variable must see the same value.
        var values = rule.Variables.ToDictionary(variable => variable, read);
        Results = [.. rule.Groups.Zip(_wasTrue, (group, wasTrue) => (IReadOnlyList<ConditionResult>)[.. group.Conditions.Select((condition, place) => Judge(condition, values[condition.Variable], ref wasTrue[place]))])];
        var result = Join(rule.Joined, rule.Groups.Zip(Results, (group, results) => Join(group.Joined, results.Select(found => found.IsTrue))));

        // While it is unknown, what was known before still holds.
        var triggers = result == true && !_hasTriggered;
        _hasTriggered = result ?? _hasTriggered;
        return triggers;
    }

    /// <summary>The first value is the reference, and each other one that comes takes its place.</summary>
    private bool LookForChange(AlertCondition condition, CurrentValue? value)
    {
        var triggers = value is not null && _reference is not null && value.Value != _reference;
        _reference = value?.Value ?? _reference;
        Results = [[new(condition, value, value is null ? null : triggers)]];
        return triggers;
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
