using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Alerts;

/// <summary>What one enabled alert remembers from one evaluation to the next, so that it triggers once per occurrence.</summary>
public sealed class AlertWatch(AlertRule rule)
{
    private bool _hasTriggered;

    public AlertRule Rule => rule;

    /// <summary>What the last evaluation found, in the shape of the groups.</summary>
    public IReadOnlyList<IReadOnlyList<ConditionResult>> Results { get; private set; } = [];

    /// <summary>Evaluates the alert with the values of now.</summary>
    /// <param name="read">Gives the value of a variable, or null when it has none that is current.</param>
    /// <returns>Whether the alert triggers.</returns>
    public bool Look(Func<VariableId, CurrentValue?> read)
    {
        // Two conditions on one variable must see the same value.
        var values = rule.Variables.ToDictionary(variable => variable, read);
        Results = [.. rule.Groups.Select(group => (IReadOnlyList<ConditionResult>)[.. group.Conditions.Select(condition => Judge(condition, values[condition.Variable]))])];
        var result = Join(rule.Joined, rule.Groups.Zip(Results, (group, results) => Join(group.Joined, results.Select(found => found.IsTrue))));

        // While it is unknown, what was known before still holds.
        var triggers = result == true && !_hasTriggered;
        _hasTriggered = result ?? _hasTriggered;
        return triggers;
    }

    private static ConditionResult Judge(AlertCondition condition, CurrentValue? value) =>
        new(condition, value, value is null ? null : condition.Comparison.Evaluate(value));

    // On values that may be unknown, these operators are the logic of three values.
    private static bool? Join(Joining joined, IEnumerable<bool?> results) =>
        joined == Joining.All ? results.Aggregate((all, one) => all & one) : results.Aggregate((any, one) => any | one);
}
