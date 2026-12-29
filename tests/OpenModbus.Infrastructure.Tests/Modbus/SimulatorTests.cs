using System.Net.Sockets;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class SimulatorTests
{
    [Theory(DisplayName = "TCP-35 the simulator answers a request outside its ranges with exception 02")]
    [InlineData(1, 1999, 2)]
    [InlineData(2, 2000, 1)]
    [InlineData(3, 199, 2)]
    [InlineData(4, 200, 1)]
    public async Task RefusesUnservedAddress(byte function, int address, byte quantity)
    {
        using var server = SimulatedServer.Start();
        using var client = new TcpClient();
        await client.ConnectAsync(SimulatedServer.Host, server.Port, TestContext.Current.CancellationToken);
        var stream = client.GetStream();
        byte[] request = [0, 9, 0, 0, 0, 6, 1, function, (byte)(address >> 8), (byte)address, 0, quantity];

        await stream.WriteAsync(request, TestContext.Current.CancellationToken);
        var answer = new byte[9];
        await stream.ReadExactlyAsync(answer, TestContext.Current.CancellationToken);

        Assert.Equal([0, 9, 0, 0, 0, 3, 1, (byte)(function | 0x80), 2], answer);
    }
}
