using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Alerts;

/// <summary>A variable of an alert without a current value.</summary>
public sealed record UnavailableVariable(VariableId Id, string Name, Unavailability Reason);
