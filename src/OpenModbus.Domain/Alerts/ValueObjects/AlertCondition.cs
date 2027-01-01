using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Alerts;

/// <summary>One comparison of one variable of the connection.</summary>
public sealed record AlertCondition(VariableId Variable, Comparison Comparison);
