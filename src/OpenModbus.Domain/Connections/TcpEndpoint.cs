namespace OpenModbus.Domain.Connections;

public sealed record TcpEndpoint(ServerHost Host, TcpPort Port);
