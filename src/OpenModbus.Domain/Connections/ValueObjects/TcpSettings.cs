namespace OpenModbus.Domain.Connections;

public sealed record TcpSettings(TcpEndpoint Endpoint, UnitId Unit, ResponseTimeout Timeout);
