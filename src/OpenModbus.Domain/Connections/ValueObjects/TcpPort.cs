namespace OpenModbus.Domain.Connections;

/// <summary>The TCP port of a server.</summary>
public sealed record TcpPort
{
    public const int Min = 1;
    public const int Max = 65_535;

    private TcpPort(int value) => Value = value;

    public int Value { get; }

    public static Result<TcpPort> Create(int entered) =>
        entered is < Min or > Max ? InputError.PortOutOfRange : new TcpPort(entered);
}
