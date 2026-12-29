using System.Net;
using System.Net.Sockets;
using OpenModbus.Application.Connections;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class HostTests : ModbusTestBase
{
    [Theory(DisplayName = "TCP-03 a server is reached by name and by IPv4 address")]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    public async Task ReachesIpv4(string host) => await AssertOpensAsync(host, Server.Port);

    [Fact(DisplayName = "TCP-03 a server is reached by IPv6 address")]
    public async Task ReachesIpv6()
    {
        using var listener = new TcpListener(IPAddress.IPv6Loopback, 0);
        listener.Start();

        await AssertOpensAsync("::1", ((IPEndPoint)listener.LocalEndpoint).Port);
    }

    private async Task AssertOpensAsync(string host, int port)
    {
        using var connection = Assert.IsType<ConnectOutcome.Opened>(await ConnectAsync(host, port)).Connection;
        Assert.NotNull(connection);
    }
}
