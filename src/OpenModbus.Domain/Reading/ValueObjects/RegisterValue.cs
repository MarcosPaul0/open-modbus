namespace OpenModbus.Domain.Reading;

/// <summary>The raw 16 bits of a register and the ways to read them.</summary>
public sealed record RegisterValue(ushort Unsigned)
{
    public short Signed => unchecked((short)Unsigned);

    public string Hexadecimal => $"0x{Unsigned:X4}";

    /// <summary>From bit 15 to bit 0, which is the least significant.</summary>
    public IReadOnlyList<RegisterBit> Bits =>
        [.. Enumerable.Range(0, 16).Select(index => 15 - index).Select(number => new RegisterBit(number, ((Unsigned >> number) & 1) == 1))];
}
