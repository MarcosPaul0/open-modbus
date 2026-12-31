using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Connections;

/// <summary>A connection that opens without saying anything about the device.</summary>
public sealed class ProvenDeviceTests
{
    private readonly FakeConnector _connector = new();
    private readonly DeviceSession _session;

    public ProvenDeviceTests() => _session = new DeviceSession(_connector);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "RTU-23 a serial connection is open only after the device answered a read of holding register 0, also with an exception")]
    [InlineData(null)]
    [InlineData((byte)2)]
    [InlineData((byte)4)]
    public async Task OpensAfterAnswer(byte? exception)
    {
        var answer = new TaskCompletionSource<ReadOutcome>();
        _connector.Answer = _ => answer.Task;
        var changes = 0;
        _session.ConnectionChanged += (_, _) => changes++;
        var connect = _session.ConnectAsync(SerialSamples.Settings(unit: 7), Token);

        Assert.False(connect.IsCompleted);
        Assert.False(_session.IsConnected);
        Assert.Equal(0, changes);
        answer.SetResult(exception is { } code ? new ReadOutcome.DeviceException(code) : new ReadOutcome.Values([5]));

        Assert.Null(await connect);
        Assert.True(_session.IsConnected);
        Assert.Equal((1, 1, 1), (changes, _session.Opened, _session.Answered));
        var (unit, range) = Assert.Single(Assert.Single(_connector.Connections).Reads);
        Assert.Equal((7, ModbusArea.HoldingRegisters, 0, 1), (unit.Value, range.Area, range.Start.Value, range.Quantity));
    }

    [Theory(DisplayName = "RTU-23 an exception of a gateway does not prove the device")]
    [InlineData(0x0A)]
    [InlineData(0x0B)]
    public async Task RefusesGateway(byte code)
    {
        _connector.Answer = _ => Task.FromResult<ReadOutcome>(new ReadOutcome.DeviceException(code));

        Assert.Equal(ConnectionFailure.DeviceUnreachable, await _session.ConnectAsync(SerialSamples.Settings(), Token));

        Assert.False(_session.IsConnected);
        Assert.True(Assert.Single(_connector.Connections).IsClosed);
    }

    [Fact(DisplayName = "RTU-24 RTU-26 a device that does not answer leaves nothing open, and nobody hears of a connection")]
    public async Task ReleasesSilentDevice()
    {
        _connector.Answer = _ => Task.FromResult<ReadOutcome>(new ReadOutcome.Failed(ConnectionFailure.ResponseTimeout));
        var changes = 0;
        _session.ConnectionChanged += (_, _) => changes++;

        Assert.Equal(ConnectionFailure.ResponseTimeout, await _session.ConnectAsync(SerialSamples.Settings(), Token));

        Assert.False(_session.IsConnected);
        Assert.Equal((0, 0, 0), (changes, _session.Opened, _session.Answered));
        Assert.All(_connector.Connections, connection => Assert.True(connection.IsClosed));
    }

    [Fact(DisplayName = "RTU-26 cancelling while the device proves itself closes the port")]
    public async Task CancelsProof()
    {
        _connector.Answer = _ => new TaskCompletionSource<ReadOutcome>().Task;
        using var user = new CancellationTokenSource();
        var connect = _session.ConnectAsync(SerialSamples.Settings(), user.Token);

        await user.CancelAsync();

        Assert.Equal(ConnectionFailure.Cancelled, await connect);
        Assert.True(Assert.Single(_connector.Connections).IsClosed);
    }

    [Fact(DisplayName = "RTU-25 a test of a serial connection sends one read, and closes the port")]
    public async Task TestsOnce()
    {
        Assert.IsType<TestOutcome.Succeeded>(await _session.TestAsync(SerialSamples.Settings(), Token));

        var connection = Assert.Single(_connector.Connections);
        Assert.Single(connection.Reads);
        Assert.True(connection.IsClosed);
    }

    [Fact(DisplayName = "RTU-23 a TCP connection still opens without a request")]
    public async Task TcpNeedsNoProof()
    {
        var tcp = new TcpSettings(new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!);

        Assert.Null(await _session.ConnectAsync(tcp, Token));

        Assert.Empty(Assert.Single(_connector.Connections).Reads);
    }
}
