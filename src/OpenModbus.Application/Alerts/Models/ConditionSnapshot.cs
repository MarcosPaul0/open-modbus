using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Alerts;

/// <summary>A condition as it was when an alert triggered. It keeps no text but the names, so that the language may still change.</summary>
/// <param name="Value">Null when the variable had no current value.</param>
/// <param name="Display">How a value of the variable is written, also when there was none, or null for what is not a number.</param>
/// <param name="IsTrue">Null when it was unknown.</param>
public sealed record ConditionSnapshot(string Variable, Comparison Comparison, VariableValue? Value, NumberDisplay? Display, bool? IsTrue);
