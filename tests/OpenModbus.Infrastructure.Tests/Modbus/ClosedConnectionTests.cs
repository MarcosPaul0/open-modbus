using System.Net.Sockets;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class ClosedConnectionTests
{
    [Fact(DisplayName = "VAR-48 a connection that was closed at the moment of a read must not be used, and that is no crash")]
    public async Task ClosedUnderRead()
    {
        using var server = SimulatedServer.Start();
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(SimulatedServer.Host, server.Port, TestContext.Current.CancellationToken);
        using var connection = new FluentModbusConnection(tcp, TimeProvider.System);
        Assert.False(connection.HasUnexpectedData);

        tcp.Client.Dispose();

        Assert.True(connection.HasUnexpectedData);
    }
}
