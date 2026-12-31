namespace OpenModbus.Application.Alerts;

/// <summary>An alert triggered. It keeps the names and the values of that moment, whatever happens to them later.</summary>
/// <param name="At">When the device gave the answer that caused it.</param>
/// <param name="Alert">The name of the alert, or null for the one about the communication, which has none.</param>
/// <param name="Connection">The name of the connection.</param>
public sealed record AlertEvent(DateTimeOffset At, string? Alert, string Connection, Delivery Delivery, AlertCause Cause);
