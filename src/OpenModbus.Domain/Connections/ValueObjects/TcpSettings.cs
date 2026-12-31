namespace OpenModbus.Domain.Connections;

public sealed record TcpSettings(TcpEndpoint Endpoint, UnitId Unit, ResponseTimeout Timeout) : ConnectionSettings(Unit, Timeout)
{
    public override bool HasSameTarget(ConnectionSettings other) => other is TcpSettings tcp && tcp.Endpoint == Endpoint;
}
