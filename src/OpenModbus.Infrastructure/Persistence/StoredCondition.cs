namespace OpenModbus.Infrastructure.Persistence;

/// <summary>A condition of an alert as every format stores it.</summary>
/// <param name="Variable">What tells the variable in that format: its ID or its name.</param>
/// <param name="Low">The only limit, or the lower one. A comparison of a state has no limit and no hysteresis.</param>
internal sealed record StoredCondition(string? Variable, string? Comparison, string? Low, string? High, string? Hysteresis);
