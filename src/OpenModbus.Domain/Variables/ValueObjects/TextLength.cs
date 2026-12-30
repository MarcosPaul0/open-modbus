using OpenModbus.Domain.Reading;

namespace OpenModbus.Domain.Variables;

/// <summary>How many registers a text takes, with two characters in each.</summary>
public sealed record TextLength
{
    public const int Max = ReadRange.MaxRegisters;

    private TextLength(int value) => Value = value;

    public int Value { get; }

    public static Result<TextLength> Create(int entered) => entered is < 1 or > Max ? InputError.TextLengthOutOfRange : new TextLength(entered);
}
