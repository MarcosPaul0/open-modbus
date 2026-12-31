namespace OpenModbus.Infrastructure.Persistence;

/// <summary>A condition of an alert as every format stores it.</summary>
/// <param name="Variable">What tells the variable in that format: its ID or its name.</param>
internal sealed record StoredCondition(string? Variable, string? Comparison);
