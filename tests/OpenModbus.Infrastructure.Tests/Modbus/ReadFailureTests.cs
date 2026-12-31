using System.Net.Sockets;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class ReadFailureTests : ModbusTestBase
{
    [Fact(DisplayName = "TCP-24 a device that does not answer ends the read exactly at the timeout")]
    public async Task TimesOut()
    {
        Server.StaySilent();
        using var connection = await OpenAsync();
        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 0, 1);
        await Server.WaitForRequestsAsync(1, Token);

        Time.Advance(TimeSpan.FromMilliseconds(999));
        Assert.False(read.IsCompleted);
        Time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(Failed(ConnectionFailure.ResponseTimeout), await read);
    }

    [Fact(DisplayName = "TCP-23 a read cancelled by the user ends as cancelled")]
    public async Task IsCancelled()
    {
        Server.StaySilent();
        using var connection = await OpenAsync();
        using var user = new CancellationTokenSource();
        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 0, 1, token: user.Token);
        await Server.WaitForRequestsAsync(1, Token);

        await user.CancelAsync();

        Assert.Equal(Failed(ConnectionFailure.Cancelled), await read);
    }

    [Theory(DisplayName = "TCP-25 a response that does not fit the request is malformed")]
    [InlineData(new byte[] { 3, 2, 0, 1 })]
    [InlineData(new byte[] { 3, 6, 0, 1, 0, 2, 0, 3 })]
    [InlineData(new byte[] { 4, 4, 0, 1, 0, 2 })]
    [InlineData(new byte[] { 3, 9, 0, 1, 0, 2 })]
    [InlineData(new byte[] { 0x83 })]
    [InlineData(new byte[] { })]
    public async Task IsMalformed(byte[] answer)
    {
        Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Raw(answer));

        Assert.Equal(Failed(ConnectionFailure.MalformedResponse), await ReadAsync(ModbusArea.HoldingRegisters, 0, 2));
    }

    [Theory(DisplayName = "TCP-21 an answer to another request or from another device is never taken as the result")]
    [InlineData(5, 0)]
    [InlineData(0, 1)]
    public async Task RefusesWrongHeader(byte transactionOffset, byte unitOffset)
    {
        Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.WrongHeader(transactionOffset, unitOffset));

        Assert.Equal(Failed(ConnectionFailure.MalformedResponse), await ReadAsync(ModbusArea.HoldingRegisters, 0, 2));
    }

    [Fact(DisplayName = "TCP-21 a late answer that arrives while the next read waits is never taken as its result")]
    public async Task RefusesLateAnswer()
    {
        using var connection = await OpenAsync();
        await ReadAsync(connection, ModbusArea.HoldingRegisters, 0, 1);
        Server.StaySilent();
        var read = ReadAsync(connection, ModbusArea.HoldingRegisters, 50, 1);
        await Server.WaitForRequestsAsync(2, Token);

        await Server.SendUnrequestedAsync(3, 2, 0x11, 0x11);

        Assert.Equal(Failed(ConnectionFailure.MalformedResponse), await read);
    }

    [Fact(DisplayName = "TCP-25 a server that closes the connection is told apart")]
    public async Task IsClosedByServer()
    {
        Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());

        Assert.Equal(Failed(ConnectionFailure.ClosedByServer), await ReadAsync(ModbusArea.HoldingRegisters, 0, 2));
    }

    [Theory(DisplayName = "TCP-25 a network error during a read keeps its cause, also inside the error of the stream")]
    [InlineData(SocketError.NetworkUnreachable, ConnectionFailure.NetworkUnreachable)]
    [InlineData(SocketError.HostUnreachable, ConnectionFailure.NetworkUnreachable)]
    [InlineData(SocketError.TimedOut, ConnectionFailure.ResponseTimeout)]
    [InlineData(SocketError.ConnectionReset, ConnectionFailure.ClosedByServer)]
    [InlineData(SocketError.AccessDenied, ConnectionFailure.Other)]
    public void KeepsCause(SocketError error, ConnectionFailure failure)
    {
        using var deadline = new Deadline(Timeout, Time, Token);
        var socket = new SocketException((int)error);

        Assert.Equal(Failed(failure), FailureMapper.FromRead(socket, deadline, new TcpTransportFactory()));
        Assert.Equal(Failed(failure), FailureMapper.FromRead(new IOException("stream", socket), deadline, new TcpTransportFactory()));
    }

    private static ReadOutcome Failed(ConnectionFailure failure) => new ReadOutcome.Failed(failure);
}
