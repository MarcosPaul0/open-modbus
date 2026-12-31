using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>The settings of a connection as every format stores them. What does not apply to the type is null.</summary>
internal sealed record StoredConnection(string? Type, int? Unit, int? TimeoutMs)
{
    public const string Tcp = "tcp";
    public const string Rtu = "rtu";

    private const string Even = "even";
    private const string Odd = "odd";
    private const string None = "none";

    public string? Host { get; init; }

    public int? Port { get; init; }

    public string? SerialPort { get; init; }

    public int? BaudRate { get; init; }

    public string? Parity { get; init; }

    public int? StopBits { get; init; }

    public static StoredConnection Of(ConnectionSettings settings) => settings switch
    {
        TcpSettings { Endpoint: var server } => new(Tcp, settings.Unit.Value, settings.Timeout.Value) { Host = server.Host.Value, Port = server.Port.Value },
        RtuSettings { Line: var line } => new(Rtu, settings.Unit.Value, settings.Timeout.Value)
        {
            SerialPort = line.Port.Value,
            BaudRate = line.Speed.Value,
            Parity = Of(line.Parity),
            StopBits = (int)line.StopBits,
        },
        _ => throw new ArgumentOutOfRangeException(nameof(settings)),
    };

    /// <summary>The settings, or null when something is missing or invalid.</summary>
    public ConnectionSettings? ToSettings() =>
        UnitId.Create(Unit ?? -1).Value is { } unit && ResponseTimeout.Create(TimeoutMs ?? -1).Value is { } timeout
            ? Type switch
            {
                Tcp => ToTcp(unit, timeout),
                Rtu => ToRtu(unit, timeout),
                _ => null,
            }
            : null;

    private TcpSettings? ToTcp(UnitId unit, ResponseTimeout timeout) =>
        ServerHost.Create(Host).Value is { } host && TcpPort.Create(Port ?? -1).Value is { } port
            ? new(new(host, port), unit, timeout)
            : null;

    private RtuSettings? ToRtu(UnitId unit, ResponseTimeout timeout) =>
        SerialPortName.Create(SerialPort).Value is { } port
        && Domain.Connections.BaudRate.Create(BaudRate ?? -1).Value is { } speed
        && ParityOf(Parity) is { } parity
        && StopBits is (int)Domain.Connections.StopBits.One or (int)Domain.Connections.StopBits.Two
            ? RtuSettings.Create(new(port, speed, parity, (StopBits)StopBits), unit, timeout).Value
            : null;

    private static string Of(SerialParity parity) => parity switch
    {
        SerialParity.Even => Even,
        SerialParity.Odd => Odd,
        SerialParity.None => None,
        _ => throw new ArgumentOutOfRangeException(nameof(parity)),
    };

    private static SerialParity? ParityOf(string? stored) => stored switch
    {
        Even => SerialParity.Even,
        Odd => SerialParity.Odd,
        None => SerialParity.None,
        _ => null,
    };
}
