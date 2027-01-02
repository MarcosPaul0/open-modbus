using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Tests.Reading;

public sealed class ReadRangeTests
{
    [Theory(DisplayName = "TCP-15 a range within the limits of the protocol is accepted")]
    [InlineData(ModbusArea.Coils, 0, 2000)]
    [InlineData(ModbusArea.DiscreteInputs, 0, 2000)]
    [InlineData(ModbusArea.HoldingRegisters, 0, 125)]
    [InlineData(ModbusArea.InputRegisters, 65535, 1)]
    [InlineData(ModbusArea.HoldingRegisters, 65411, 125)]
    public void Accepts(ModbusArea area, int start, int quantity)
    {
        var range = ReadRange.Create(area, Address(start), quantity).Value;

        Assert.NotNull(range);
        Assert.Equal((area, start, quantity), (range.Area, range.Start.Value, range.Quantity));
    }

    [Theory(DisplayName = "TCP-15 a range beyond the limits of the protocol is refused")]
    [InlineData(ModbusArea.Coils, 0, 0)]
    [InlineData(ModbusArea.Coils, 0, 2001)]
    [InlineData(ModbusArea.DiscreteInputs, 0, 2001)]
    [InlineData(ModbusArea.HoldingRegisters, 0, 126)]
    [InlineData(ModbusArea.InputRegisters, 0, 126)]
    [InlineData(ModbusArea.InputRegisters, 65535, 2)]
    [InlineData(ModbusArea.HoldingRegisters, 65412, 125)]
    public void Refuses(ModbusArea area, int start, int quantity) =>
        Assert.Equal(InputError.QuantityOutOfRange, ReadRange.Create(area, Address(start), quantity).Error);

    private static ModbusAddress Address(int value) => ModbusAddress.Create(value, AddressBase.Zero).Value!;
}
