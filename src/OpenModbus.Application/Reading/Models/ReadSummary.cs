namespace OpenModbus.Application.Reading;

/// <summary>How many requests read every observed variable together.</summary>
public sealed record ReadSummary(int Variables, int Requests);
