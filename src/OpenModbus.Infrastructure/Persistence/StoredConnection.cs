using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>The settings of a connection as every format stores them. What does not apply to the type is null.</summary>
internal sealed record StoredConnection(string? Type, string? Host, int? Port, int? Unit, int? TimeoutMs)
{
    public const string Tcp = "tcp";

    public static StoredConnection Of(ConnectionSettings settings) => settings switch
    {
        TcpSettings tcp => new(Tcp, tcp.Endpoint.Host.Value, tcp.Endpoint.Port.Value, tcp.Unit.Value, tcp.Timeout.Value),
        _ => throw new ArgumentOutOfRangeException(nameof(settings)),
    };

    /// <summary>The settings, or null when something is missing or invalid.</summary>
    public ConnectionSettings? ToSettings() =>
        UnitId.Create(Unit ?? -1).Value is { } unit && ResponseTimeout.Create(TimeoutMs ?? -1).Value is { } timeout
            ? Type switch
            {
                Tcp => ServerHost.Create(Host).Value is { } host && TcpPort.Create(Port ?? -1).Value is { } port
                    ? new TcpSettings(new(host, port), unit, timeout)
                    : null,
                _ => null,
            }
            : null;
}
