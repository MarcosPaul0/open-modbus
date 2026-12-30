using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Reading;

/// <summary>How far neighboring variables may be read together in one request.</summary>
public sealed record Grouping
{
    public const int MaxLargestGap = 125;

    private Grouping(bool isOn, int largestGap, int maxRegisters, int maxBits) =>
        (IsOn, LargestGap, MaxRegisters, MaxBits) = (isOn, largestGap, maxRegisters, maxBits);

    public static Grouping Default { get; } = new(isOn: true, largestGap: 50, ReadRange.MaxRegisters, ReadRange.MaxBits);

    /// <summary>When it is off, each variable has its own request.</summary>
    public bool IsOn { get; }

    /// <summary>How many addresses that nobody asked for may be read to join two neighbors.</summary>
    public int LargestGap { get; }

    /// <summary>The most registers in one request.</summary>
    public int MaxRegisters { get; }

    /// <summary>The most coils or discrete inputs in one request.</summary>
    public int MaxBits { get; }

    public static Result<Grouping> Create(bool isOn, int largestGap, int maxRegisters, int maxBits) =>
        largestGap is < 0 or > MaxLargestGap ? InputError.LargestGapOutOfRange
            : maxRegisters is < 1 or > ReadRange.MaxRegisters ? InputError.MaxRegistersOutOfRange
            : maxBits is < 1 or > ReadRange.MaxBits ? InputError.MaxBitsOutOfRange
            : new Grouping(isOn, largestGap, maxRegisters, maxBits);

    /// <summary>The most addresses in one request to that area.</summary>
    public int LimitOf(ModbusArea area) => area.IsBits() ? MaxBits : MaxRegisters;

    /// <summary>Whether a value of that size fits in one request, which it never leaves.</summary>
    public bool Allows(ReadRange range) => range.Quantity <= LimitOf(range.Area);
}
