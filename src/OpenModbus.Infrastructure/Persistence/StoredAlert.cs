using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>An alert as the values that go to the disk, whatever the format of the file.</summary>
internal sealed record StoredAlert(string? Name, string? JoinedBy, int? SecondsInCondition, int? SecondsBetween, bool? IsEnabled, IReadOnlyList<StoredGroup> Groups)
{
    private static readonly IReadOnlyDictionary<Joining, string> _joinings = new Dictionary<Joining, string>
    {
        [Joining.All] = "all",
        [Joining.Any] = "any",
    };

    private static readonly IReadOnlyDictionary<ComparisonKind, string> _comparisons = new Dictionary<ComparisonKind, string>
    {
        [ComparisonKind.ChangesToTrue] = "changes-to-true",
        [ComparisonKind.ChangesToFalse] = "changes-to-false",
        [ComparisonKind.AnyChange] = "any-change",
        [ComparisonKind.Greater] = "greater",
        [ComparisonKind.Less] = "less",
        [ComparisonKind.Equal] = "equal",
        [ComparisonKind.Inside] = "inside",
        [ComparisonKind.Outside] = "outside",
    };

    /// <param name="reference">What tells a variable in that format.</param>
    public static StoredAlert Of(AlertRule alert, Func<VariableId, string> reference) => new(
        alert.Name.Value,
        _joinings[alert.Joined],
        alert.Timing.SecondsInCondition,
        alert.Timing.SecondsBetween,
        alert.IsEnabled,
        [.. alert.Groups.Select(group => new StoredGroup(_joinings[group.Joined], [.. group.Conditions.Select(condition => Of(condition, reference(condition.Variable)))]))]);

    /// <summary>The alert, or null when some value of it makes no sense.</summary>
    /// <param name="variable">The variable that a reference tells, or null when there is none.</param>
    public AlertRule? ToAlert(AlertId id, Func<string?, VariableId?> variable) =>
        AlertName.Create(Name).Value is { } name
        && _joinings.KeyOf(JoinedBy) is { } joined
        && AlertTiming.Create(SecondsInCondition ?? -1, SecondsBetween ?? -1).Value is { } timing
        && IsEnabled is { } isEnabled
        && AllOrNull(Groups, group => ToGroup(group, variable)) is { } groups
            ? AlertRule.Create(id, name, joined, groups, timing, isEnabled).Value
            : null;

    private static StoredCondition Of(AlertCondition condition, string variable)
    {
        var number = condition.Comparison as Comparison.OfNumber;
        return new(
            variable,
            _comparisons[condition.Comparison.Kind],
            number is null ? null : StoredNames.Text(number.Low),
            number?.High is { } high ? StoredNames.Text(high) : null,
            number is null ? null : StoredNames.Text(number.Hysteresis));
    }

    private static ConditionGroup? ToGroup(StoredGroup stored, Func<string?, VariableId?> variable) =>
        _joinings.KeyOf(stored.JoinedBy) is { } joined && AllOrNull(stored.Conditions, condition => ToCondition(condition, variable)) is { } conditions
            ? new(joined, conditions)
            : null;

    private static AlertCondition? ToCondition(StoredCondition stored, Func<string?, VariableId?> variable) =>
        variable(stored.Variable) is { } id && ToComparison(stored) is { } comparison ? new(id, comparison) : null;

    private static Comparison? ToComparison(StoredCondition stored) => _comparisons.KeyOf(stored.Comparison) switch
    {
        null => null,
        { } kind when kind.IsOfNumber() => Comparison.Create(kind, DecimalInput.Parse(stored.Low), DecimalInput.Parse(stored.High), DecimalInput.Parse(stored.Hysteresis)).Value,
        ComparisonKind.AnyChange => new Comparison.OfChange(),
        { } kind => new Comparison.OfState(kind),
    };

    /// <summary>Every item converted, or null when one of them cannot be.</summary>
    private static List<T>? AllOrNull<TStored, T>(IReadOnlyList<TStored> stored, Func<TStored, T?> convert)
        where T : class
    {
        List<T> converted = [.. stored.Select(convert).OfType<T>()];
        return converted.Count == stored.Count ? converted : null;
    }
}
