using System.Net;
using System.Net.Sockets;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class ConnectFailureTests : ModbusTestBase
{
    [Fact(DisplayName = "TCP-25 a port that nobody serves is a refused connection")]
    public async Task IsRefused()
    {
        var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();

        Assert.Equal(Failed(ConnectionFailure.Refused), await ConnectAsync(SimulatedServer.Host, port));
    }

    [Theory(DisplayName = "TCP-25 a name that does not exist or cannot exist is a host not found")]
    [InlineData("no-such-host.invalid", 1)]
    [InlineData("a", 300)]
    public async Task IsNotFound(string text, int times) =>
        Assert.Equal(Failed(ConnectionFailure.HostNotFound), await ConnectAsync(string.Concat(Enumerable.Repeat(text, times)), 502));

    [Theory(DisplayName = "TCP-25 an unreachable network is told apart from other errors")]
    [InlineData(SocketError.NetworkUnreachable, ConnectionFailure.NetworkUnreachable)]
    [InlineData(SocketError.HostUnreachable, ConnectionFailure.NetworkUnreachable)]
    [InlineData(SocketError.TryAgain, ConnectionFailure.HostNotFound)]
    [InlineData(SocketError.TimedOut, ConnectionFailure.ConnectTimeout)]
    [InlineData(SocketError.AccessDenied, ConnectionFailure.Other)]
    public async Task KeepsCause(SocketError error, ConnectionFailure failure)
    {
        var connector = new FluentModbusConnector(Time)
        {
            OpenSocketAsync = (_, _, _) => Task.FromException(new SocketException((int)error)),
        };

        Assert.Equal(Failed(failure), await connector.ConnectAsync(Endpoint, Timeout, Token));
    }

    [Fact(DisplayName = "TCP-24 a connection that does not open ends exactly at the timeout, even if the system ignores the token")]
    public async Task TimesOut()
    {
        TcpClient? socket = null;
        var connector = new FluentModbusConnector(Time)
        {
            OpenSocketAsync = (client, _, _) =>
            {
                socket = client;
                return new TaskCompletionSource().Task;
            },
        };
        var connect = connector.ConnectAsync(Endpoint, Timeout, Token);

        Time.Advance(TimeSpan.FromMilliseconds(999));
        Assert.False(connect.IsCompleted);
        Time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(Failed(ConnectionFailure.ConnectTimeout), await connect);
        Assert.Null(socket!.Client);
    }

    [Fact(DisplayName = "TCP-23 a connection cancelled by the user ends as cancelled")]
    public async Task IsCancelled()
    {
        var connector = new FluentModbusConnector(Time) { OpenSocketAsync = (_, _, token) => Task.Delay(System.Threading.Timeout.Infinite, token) };
        using var user = new CancellationTokenSource();
        var connect = connector.ConnectAsync(Endpoint, Timeout, user.Token);

        await user.CancelAsync();

        Assert.Equal(Failed(ConnectionFailure.Cancelled), await connect);
    }

    private static TcpEndpoint Endpoint { get; } = new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!);

    private static ConnectOutcome Failed(ConnectionFailure failure) => new ConnectOutcome.Failed(failure);
}
