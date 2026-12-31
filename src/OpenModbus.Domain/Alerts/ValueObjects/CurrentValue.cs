using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Alerts;

/// <summary>What a variable is worth now, and how it is written.</summary>
/// <param name="Display">Null for what is not a number.</param>
public sealed record CurrentValue(VariableValue Value, NumberDisplay? Display);
