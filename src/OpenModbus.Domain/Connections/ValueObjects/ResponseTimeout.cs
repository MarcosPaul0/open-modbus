namespace OpenModbus.Domain.Connections;

/// <summary>How long to wait for the device, in milliseconds.</summary>
public sealed record ResponseTimeout
{
    public const int Min = 100;
    public const int Max = 60_000;

    private ResponseTimeout(int value) => Value = value;

    public int Value { get; }

    public static Result<ResponseTimeout> Create(int entered) =>
        entered is < Min or > Max ? InputError.TimeoutOutOfRange : new ResponseTimeout(entered);
}
