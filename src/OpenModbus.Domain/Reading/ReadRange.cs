using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Reading;

/// <summary>Consecutive addresses that fit in one request.</summary>
public sealed record ReadRange
{
    public const int MaxBits = 2_000;
    public const int MaxRegisters = 125;

    private ReadRange(ModbusArea area, ModbusAddress start, int quantity) =>
        (Area, Start, Quantity) = (area, start, quantity);

    public ModbusArea Area { get; }

    public ModbusAddress Start { get; }

    public int Quantity { get; }

    public static Result<ReadRange> Create(ModbusArea area, ModbusAddress start, int quantity) =>
        quantity < 1 || quantity > MaxQuantity(area, start)
            ? InputError.QuantityOutOfRange
            : new ReadRange(area, start, quantity);

    /// <summary>The protocol limit, or less when the address space ends first.</summary>
    public static int MaxQuantity(ModbusArea area, ModbusAddress start) =>
        Math.Min(area.IsBits() ? MaxBits : MaxRegisters, ModbusAddress.Max + 1 - start.Value);

    public bool Contains(ModbusArea area, ModbusAddress address) =>
        area == Area && address.Value >= Start.Value && address.Value < Start.Value + Quantity;
}
