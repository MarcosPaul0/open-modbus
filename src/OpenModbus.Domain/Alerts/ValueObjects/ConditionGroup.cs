namespace OpenModbus.Domain.Alerts;

/// <summary>Conditions that give one result together. Groups do not go inside other groups.</summary>
public sealed record ConditionGroup(Joining Joined, IReadOnlyList<AlertCondition> Conditions)
{
    // A list is equal only to itself, and two groups are the same when their conditions are.
    public bool Equals(ConditionGroup? other) => other is not null && Joined == other.Joined && Conditions.SequenceEqual(other.Conditions);

    public override int GetHashCode() => HashCode.Combine(Joined, Conditions.Count);
}
