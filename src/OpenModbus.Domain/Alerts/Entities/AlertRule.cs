using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Alerts;

/// <summary>
/// The situation that the user wants to know about, under a name. A change makes a new one with the
/// same ID, so a change that could not be stored leaves the old one as it was.
/// </summary>
public sealed record AlertRule
{
    /// <summary>How many conditions all the groups have together, at most.</summary>
    public const int MaxConditions = 20;

    private AlertRule(AlertId id, AlertName name, Joining joined, IReadOnlyList<ConditionGroup> groups, AlertTiming timing, bool isEnabled) =>
        (Id, Name, Joined, Groups, Timing, IsEnabled) = (id, name, joined, groups, timing, isEnabled);

    public AlertId Id { get; }

    public AlertName Name { get; }

    /// <summary>How the results of the groups make the one of the alert.</summary>
    public Joining Joined { get; }

    public IReadOnlyList<ConditionGroup> Groups { get; }

    public AlertTiming Timing { get; }

    public bool IsEnabled { get; private init; }

    /// <summary>Until when it triggers without calling the user, or null.</summary>
    public DateTimeOffset? SilencedUntil { get; private init; }

    /// <summary>The variables of its conditions, each one once.</summary>
    public IReadOnlyList<VariableId> Variables => [.. Conditions.Select(condition => condition.Variable).Distinct()];

    public IEnumerable<AlertCondition> Conditions => Groups.SelectMany(group => group.Conditions);

    /// <summary>Whether it tells each change of one variable, and not a situation that begins and ends.</summary>
    public bool IsAnyChange => Groups[0].Conditions[0].Comparison is Comparison.OfChange;

    public static Result<AlertRule> Create(AlertId id, AlertName name, Joining joined, IReadOnlyList<ConditionGroup> groups, AlertTiming timing, bool isEnabled) =>
        groups.Any(group => group.Conditions.Count == 0) || groups.Sum(group => group.Conditions.Count) is < 1 or > MaxConditions
            ? InputError.ConditionsOutOfRange
            : groups.Sum(group => group.Conditions.Count) > 1 && groups.Any(group => group.Conditions.Any(condition => condition.Comparison is Comparison.OfChange))
            ? InputError.AnyChangeNotAlone
            : new AlertRule(id, name, joined, groups, timing, isEnabled);

    public AlertRule WithEnabled(bool isEnabled) => this with { IsEnabled = isEnabled };

    /// <param name="until">Null ends the silence.</param>
    public AlertRule WithSilence(DateTimeOffset? until) => this with { SilencedUntil = until };

    /// <summary>The same alert for another connection, without the silence.</summary>
    /// <param name="variables">The variable of the other connection in place of each one.</param>
    public AlertRule CopyTo(IReadOnlyDictionary<VariableId, VariableId> variables) => new(
        AlertId.New(),
        Name,
        Joined,
        [.. Groups.Select(group => group with { Conditions = [.. group.Conditions.Select(condition => condition with { Variable = variables[condition.Variable] })] })],
        Timing,
        IsEnabled);

    /// <summary>Whether what one remembers is good for the other, which only a silence does not change.</summary>
    public bool EvaluatesTheSameAs(AlertRule other) => WithSilence(null) == other.WithSilence(null);

    /// <summary>Whether each condition has a variable among these, with a kind of value that it can compare.</summary>
    public bool Suits(IReadOnlyList<Variable> variables) => Conditions.All(condition =>
        variables.FirstOrDefault(variable => variable.Id == condition.Variable) is { } variable && condition.Comparison.Suits(variable.Interpretation));

    // A list is equal only to itself, and two alerts are the same when their groups are.
    public bool Equals(AlertRule? other) =>
        other is not null && (Id, Name, Joined, Timing, IsEnabled, SilencedUntil) == (other.Id, other.Name, other.Joined, other.Timing, other.IsEnabled, other.SilencedUntil) && Groups.SequenceEqual(other.Groups);

    public override int GetHashCode() => HashCode.Combine(Id, Name, Joined, Groups.Count, Timing, IsEnabled, SilencedUntil);
}
