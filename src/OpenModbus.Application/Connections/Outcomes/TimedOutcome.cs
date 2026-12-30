namespace OpenModbus.Application.Connections;

/// <summary>How a request ended and how long the device took, without the wait for the turn.</summary>
public sealed record TimedOutcome(ReadOutcome Outcome, TimeSpan Time);
