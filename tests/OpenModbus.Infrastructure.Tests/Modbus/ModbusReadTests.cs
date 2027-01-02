using OpenModbus.Application.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class ModbusReadTests : ModbusTestBase
{
    [Theory(DisplayName = "TCP-08 each data type is read with its own function, for the entered address, quantity and Unit ID")]
    [InlineData(ModbusArea.Coils, 1)]
    [InlineData(ModbusArea.DiscreteInputs, 2)]
    [InlineData(ModbusArea.HoldingRegisters, 3)]
    [InlineData(ModbusArea.InputRegisters, 4)]
    public async Task UsesFunctionOfArea(ModbusArea area, byte function)
    {
        await ReadAsync(area, start: 20, quantity: 5, unit: 255);

        var request = Assert.Single(Server.Requests);
        Assert.Equal((255, function, 20, 5), (request.Unit, request.Function, request.Address, request.Quantity));
    }

    [Fact(DisplayName = "TCP-08 registers arrive in address order with the values the server holds")]
    public async Task ReadsRegisters()
    {
        Assert.Equal<ushort>([4660, 65531, 2, 3], await ValuesAsync(ModbusArea.HoldingRegisters, 0, 4));
        Assert.Equal<ushort>([1007, 1008], await ValuesAsync(ModbusArea.InputRegisters, 7, 2));
    }

    [Fact(DisplayName = "TCP-10 bits arrive in address order as 0 or 1, one per requested address")]
    public async Task ReadsBits()
    {
        Assert.Equal<ushort>([0, 1, 0, 1, 0, 1, 0, 1, 0, 1], await ValuesAsync(ModbusArea.Coils, 1, 10));
        Assert.Equal<ushort>([1, 0, 0, 1], await ValuesAsync(ModbusArea.DiscreteInputs, 9, 4));
    }

    [Theory(DisplayName = "TCP-08 the largest request of each kind returns every value")]
    [InlineData(ModbusArea.Coils, 2000)]
    [InlineData(ModbusArea.InputRegisters, 125)]
    public async Task ReadsLargestRequest(ModbusArea area, int quantity) =>
        Assert.Equal(quantity, (await ValuesAsync(area, 0, quantity)).Count);

    [Fact(DisplayName = "TCP-13 reading every data type sends only functions 01 to 04")]
    public async Task OnlyReads()
    {
        foreach (var area in Enum.GetValues<ModbusArea>())
        {
            await ReadAsync(area, 0, 1);
        }

        Assert.Equal<byte>([1, 2, 3, 4], Server.Requests.Select(request => request.Function));
    }

    private async Task<IReadOnlyList<ushort>> ValuesAsync(ModbusArea area, int start, int quantity) =>
        Assert.IsType<ReadOutcome.Values>(await ReadAsync(area, start, quantity)).Items;
}
