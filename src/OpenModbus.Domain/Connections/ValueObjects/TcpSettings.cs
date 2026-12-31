namespace OpenModbus.Domain.Connections;

public sealed record TcpSettings(TcpEndpoint Endpoint, UnitId Unit, ResponseTimeout Timeout) : ConnectionSettings(Unit, Timeout)
{
    /// <summary>The network repeats what was lost, and only a server accepts a connection.</summary>
    public override LinkRules Rules { get; } = new(Repetitions: 0, ProvesDevice: false);

    public override bool HasSameTarget(ConnectionSettings other) => other is TcpSettings tcp && tcp.Endpoint == Endpoint;
}
