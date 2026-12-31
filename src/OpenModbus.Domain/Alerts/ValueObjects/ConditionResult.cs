namespace OpenModbus.Domain.Alerts;

/// <summary>What came out of a condition in one evaluation.</summary>
/// <param name="Value">What was compared, or null when the variable had no current value.</param>
/// <param name="IsTrue">Null when it is unknown.</param>
public sealed record ConditionResult(AlertCondition Condition, CurrentValue? Value, bool? IsTrue);
