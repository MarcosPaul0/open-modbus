namespace OpenModbus.Domain.Variables;

/// <summary>One of the bits of a register. 0 is the least significant.</summary>
public sealed record BitNumber
{
    public const int Max = 15;

    private BitNumber(int value) => Value = value;

    public int Value { get; }

    public static Result<BitNumber> Create(int entered) => entered is < 0 or > Max ? InputError.BitOutOfRange : new BitNumber(entered);
}
