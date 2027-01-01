namespace OpenModbus.Infrastructure.Persistence;

/// <summary>A group of conditions as every format stores it.</summary>
internal sealed record StoredGroup(string? JoinedBy, IReadOnlyList<StoredCondition> Conditions);
