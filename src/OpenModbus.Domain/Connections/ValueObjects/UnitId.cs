namespace OpenModbus.Domain.Connections;

/// <summary>The device that answers behind an address.</summary>
public sealed record UnitId
{
    public const int Min = 0;
    public const int Max = 255;

    private UnitId(int value) => Value = value;

    public int Value { get; }

    public static Result<UnitId> Create(int entered) =>
        entered is < Min or > Max ? InputError.UnitIdOutOfRange : new UnitId(entered);
}
