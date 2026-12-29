namespace OpenModbus.Simulator;

/// <summary>A request as it arrived. Connections are numbered from 1.</summary>
public sealed record SimulatedRequest(int Connection, byte Unit, byte Function, int Address, int Quantity);
