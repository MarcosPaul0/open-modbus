namespace OpenModbus.Domain.Connections;

/// <summary>The speed of a serial line, in bits per second.</summary>
public sealed record BaudRate
{
    private BaudRate(int value) => Value = value;

    public static IReadOnlyList<int> Accepted { get; } = [1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200];

    public int Value { get; }

    public static Result<BaudRate> Create(int entered) => Accepted.Contains(entered) ? new BaudRate(entered) : InputError.SpeedNotAccepted;
}
