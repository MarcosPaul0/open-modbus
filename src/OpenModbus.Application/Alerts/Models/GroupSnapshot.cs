using OpenModbus.Domain.Alerts;

namespace OpenModbus.Application.Alerts;

/// <summary>A group of conditions as it was when an alert triggered.</summary>
public sealed record GroupSnapshot(Joining Joined, IReadOnlyList<ConditionSnapshot> Conditions);
