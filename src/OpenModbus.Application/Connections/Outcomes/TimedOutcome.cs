namespace OpenModbus.Application.Connections;

/// <summary>How a request ended and how long the device took, without what the application waited before it sent.</summary>
public sealed record TimedOutcome(ReadOutcome Outcome, TimeSpan Time);
