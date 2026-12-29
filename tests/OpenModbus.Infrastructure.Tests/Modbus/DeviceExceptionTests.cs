using OpenModbus.Application.Connections;
using OpenModbus.Domain.Variables;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class DeviceExceptionTests : ModbusTestBase
{
    [Theory(DisplayName = "TCP-18 an exception arrives with its code and the same connection reads again")]
    [InlineData(0x01)]
    [InlineData(0x02)]
    [InlineData(0x0B)]
    [InlineData(0x0C)]
    [InlineData(0xFF)]
    public async Task ReadsAfterException(byte code)
    {
        using var connection = await OpenAsync();
        Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.DeviceException(code));
        Assert.Equal(new ReadOutcome.DeviceException(code), await ReadAsync(connection, ModbusArea.HoldingRegisters, 0, 1));

        Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());

        var values = Assert.IsType<ReadOutcome.Values>(await ReadAsync(connection, ModbusArea.HoldingRegisters, 0, 1));
        Assert.Equal<ushort>([4660], values.Items);
        Assert.Equal(1, Server.AcceptedConnections);
    }

    [Fact(DisplayName = "TCP-38 the connection tells when data arrived that no request asked for")]
    public async Task NoticesUnexpectedData()
    {
        using var connection = await OpenAsync();
        await ReadAsync(connection, ModbusArea.HoldingRegisters, 0, 1);
        Assert.False(connection.HasUnexpectedData);

        await Server.SendUnrequestedAsync(3, 2, 0, 99);

        Assert.True(SpinWait.SpinUntil(() => connection.HasUnexpectedData, TimeSpan.FromSeconds(5)));
    }
}
