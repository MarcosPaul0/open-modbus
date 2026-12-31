using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Connections;

public sealed class DeviceSessionTests
{
    private readonly FakeConnector _connector = new();
    private readonly DeviceSession _session;

    public DeviceSessionTests() => _session = new DeviceSession(_connector);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "TCP-08 a read sends one request to the entered server, Unit ID and range")]
    public async Task ReadsOnce()
    {
        _connector.Answer = _ => Task.FromResult<ReadOutcome>(new ReadOutcome.Values([7, 8]));

        var outcome = await _session.ReadAsync(Settings("plc", 5020, 9), Range(3, 2), Token);

        var connection = Assert.Single(_connector.Connections);
        Assert.Equal(("plc", 5020), (connection.Endpoint.Host.Value, connection.Endpoint.Port.Value));
        var (unit, range) = Assert.Single(connection.Reads);
        Assert.Equal((9, 3, 2), (unit.Value, range.Start.Value, range.Quantity));
        Assert.Equal<ushort>([7, 8], Assert.IsType<ReadOutcome.Values>(outcome).Items);
    }

    [Fact(DisplayName = "TCP-26 the next read of the same server uses the same connection, also with another Unit ID and timeout")]
    public async Task KeepsConnection()
    {
        await _session.ReadAsync(Settings(unit: 1, timeout: 1000), Range(), Token);
        Assert.True(_session.IsConnected);
        await _session.ReadAsync(Settings(unit: 2, timeout: 5000), Range(), Token);

        var connection = Assert.Single(_connector.Connections);
        Assert.Equal(2, connection.Reads.Count);
        Assert.False(connection.IsClosed);
    }

    [Fact(DisplayName = "TCP-18 a Modbus exception keeps the same connection open")]
    public async Task ExceptionKeepsConnection()
    {
        _connector.Answer = _ => Task.FromResult<ReadOutcome>(new ReadOutcome.DeviceException(2));

        var outcome = await _session.ReadAsync(Settings(), Range(), Token);
        Assert.Equal(new ReadOutcome.DeviceException(2), outcome);
        Assert.True(_session.IsConnected);
        await _session.ReadAsync(Settings(), Range(), Token);

        Assert.False(Assert.Single(_connector.Connections).IsClosed);
    }

    [Theory(DisplayName = "TCP-28 a changed host or port closes the connection and opens one to the new server")]
    [InlineData("other", 502)]
    [InlineData("plc", 503)]
    public async Task ChangesServer(string host, int port)
    {
        await _session.ReadAsync(Settings("plc", 502), Range(), Token);
        await _session.ReadAsync(Settings(host, port), Range(), Token);

        Assert.Equal([true, false], _connector.Connections.Select(connection => connection.IsClosed));
        Assert.Equal((host, port), (_connector.Connections[1].Endpoint.Host.Value, _connector.Connections[1].Endpoint.Port.Value));
    }

    [Fact(DisplayName = "TCP-29 disconnecting closes the connection")]
    public async Task Disconnects()
    {
        await _session.ReadAsync(Settings(), Range(), Token);

        _session.Disconnect();

        Assert.False(_session.IsConnected);
        Assert.True(Assert.Single(_connector.Connections).IsClosed);
    }

    [Fact(DisplayName = "TCP-27 a read after a failure opens a new connection")]
    public async Task ReconnectsAfterFailure()
    {
        _connector.Answer = _ => Task.FromResult<ReadOutcome>(new ReadOutcome.Failed(ConnectionFailure.Other));
        await _session.ReadAsync(Settings(), Range(), Token);
        Assert.False(_session.IsConnected);
        Assert.True(_connector.Connections[0].IsClosed);

        _connector.Answer = _ => Task.FromResult<ReadOutcome>(new ReadOutcome.Values([1]));
        var outcome = await _session.ReadAsync(Settings(), Range(), Token);

        Assert.IsType<ReadOutcome.Values>(outcome);
        Assert.Equal(2, _connector.Connections.Count);
    }

    [Fact(DisplayName = "TCP-27 a read after a failed connection tries to connect again")]
    public async Task ReconnectsAfterFailedConnection()
    {
        _connector.ConnectFailure = ConnectionFailure.Other;
        Assert.Equal(new ReadOutcome.Failed(ConnectionFailure.Other), await _session.ReadAsync(Settings(), Range(), Token));
        Assert.False(_session.IsConnected);

        _connector.ConnectFailure = null;

        Assert.IsType<ReadOutcome.Values>(await _session.ReadAsync(Settings(), Range(), Token));
    }

    [Fact(DisplayName = "TCP-38 a connection that received data nobody asked for is discarded before the next read")]
    public async Task DiscardsUnexpectedData()
    {
        await _session.ReadAsync(Settings(), Range(), Token);
        _connector.Connections[0].HasUnexpectedData = true;

        await _session.ReadAsync(Settings(), Range(), Token);

        Assert.Equal([true, false], _connector.Connections.Select(connection => connection.IsClosed));
        Assert.Equal([1, 1], _connector.Connections.Select(connection => connection.Reads.Count));
    }

    [Fact(DisplayName = "TCP-12 VAR-42 a second read waits while one is running, and nothing more reaches the server")]
    public async Task RunsOneAtATime()
    {
        var answer = new TaskCompletionSource<ReadOutcome>();
        _connector.Answer = _ => answer.Task;
        var first = _session.ReadAsync(Settings(), Range(), Token);

        var second = _session.ReadAsync(Settings(), Range(5), Token);
        Assert.False(second.IsCompleted);
        Assert.Throws<InvalidOperationException>(_session.Disconnect);

        Assert.Single(Assert.Single(_connector.Connections).Reads);
        answer.SetResult(new ReadOutcome.Values([1]));
        Assert.IsType<ReadOutcome.Values>(await first);
        Assert.IsType<ReadOutcome.Values>(await second);
        Assert.Equal([0, 5], _connector.Connections[0].Reads.Select(read => read.Range.Start.Value));
    }

    [Fact(DisplayName = "VAR-42 what the user asks for goes right after the pending request, before the observation")]
    public async Task UserGoesFirst()
    {
        var answer = new TaskCompletionSource<ReadOutcome>();
        _connector.Answer = _ => answer.Task;
        await _session.ConnectAsync(Settings(), Token);
        var pending = _session.ObserveAsync(Range(0), Token);
        var observed = _session.ObserveAsync(Range(1), Token);
        var tested = _session.ReadIfOpenAsync(Range(2), Token);
        var read = _session.ReadAsync(Settings(), Range(3), Token);

        answer.SetResult(new ReadOutcome.Values([1]));
        await Task.WhenAll(new Task[] { pending, observed, tested, read });

        Assert.Equal([0, 2, 3, 1], Assert.Single(_connector.Connections).Reads.Select(sent => sent.Range.Start.Value));
    }

    [Fact(DisplayName = "VAR-42 a cancelled test that was waiting sends nothing and leaves the connection open")]
    public async Task CancelledTestGivesUpItsTurn()
    {
        var answer = new TaskCompletionSource<ReadOutcome>();
        _connector.Answer = _ => answer.Task;
        await _session.ConnectAsync(Settings(), Token);
        var pending = _session.ObserveAsync(Range(), Token);
        using var stop = new CancellationTokenSource();
        var waiting = _session.ReadIfOpenAsync(Range(2), stop.Token);

        await stop.CancelAsync();

        Assert.Equal(new ReadOutcome.Failed(ConnectionFailure.Cancelled), await waiting);
        answer.SetResult(new ReadOutcome.Values([1]));
        Assert.IsType<ReadOutcome.Values>((await pending)?.Outcome);
        Assert.True(_session.IsConnected);
        Assert.Single(_connector.Connections[0].Reads);
    }

    [Fact(DisplayName = "TCP-23 ALERT-46 a one-off read cancelled while it waits sends nothing and leaves the connection open")]
    public async Task CancelledReadGivesUpItsTurn()
    {
        var answer = new TaskCompletionSource<ReadOutcome>();
        _connector.Answer = _ => answer.Task;
        await _session.ConnectAsync(Settings(), Token);
        var pending = _session.ObserveAsync(Range(), Token);
        using var stop = new CancellationTokenSource();
        var waiting = _session.ReadAsync(Settings(), Range(2), stop.Token);

        await stop.CancelAsync();

        Assert.Equal(new ReadOutcome.Failed(ConnectionFailure.Cancelled), await waiting);
        answer.SetResult(new ReadOutcome.Values([1]));
        Assert.IsType<ReadOutcome.Values>((await pending)?.Outcome);
        Assert.True(_session.IsConnected);
        Assert.Null(_session.Drop);
        Assert.Single(_connector.Connections[0].Reads);
    }

    [Theory(DisplayName = "TCP-21 a timeout, a cancellation or a malformed response closes the connection")]
    [InlineData(ConnectionFailure.ResponseTimeout)]
    [InlineData(ConnectionFailure.Cancelled)]
    [InlineData(ConnectionFailure.MalformedResponse)]
    public async Task ClosesAfterFailure(ConnectionFailure failure)
    {
        _connector.Answer = _ => Task.FromResult<ReadOutcome>(new ReadOutcome.Failed(failure));

        Assert.Equal(new ReadOutcome.Failed(failure), await _session.ReadAsync(Settings(), Range(), Token));

        Assert.True(Assert.Single(_connector.Connections).IsClosed);
        Assert.False(_session.IsConnected);
    }

    [Fact(DisplayName = "TCP-30 ending the application closes an idle connection")]
    public async Task DisposeClosesConnection()
    {
        await _session.ReadAsync(Settings(), Range(), Token);

        _session.Dispose();

        Assert.True(Assert.Single(_connector.Connections).IsClosed);
    }

    [Fact(DisplayName = "TCP-30 a connection that opens after the application ended is closed at once")]
    public async Task DisposeWhileOpening()
    {
        var opening = new TaskCompletionSource();
        _connector.Opening = opening.Task;
        var read = _session.ReadAsync(Settings(), Range(), Token);

        _session.Dispose();
        opening.SetResult();

        Assert.Equal(new ReadOutcome.Failed(ConnectionFailure.Cancelled), await read);
        var connection = Assert.Single(_connector.Connections);
        Assert.True(connection.IsClosed);
        Assert.Empty(connection.Reads);
    }

    [Fact(DisplayName = "PROF-41 connecting closes the open connection, opens a new one and sends nothing, and the next read uses it")]
    public async Task Connects()
    {
        await _session.ReadAsync(Settings(), Range(), Token);

        Assert.Null(await _session.ConnectAsync(Settings(), Token));

        Assert.True(_connector.Connections[0].IsClosed);
        Assert.False(_connector.Connections[1].IsClosed);
        Assert.Empty(_connector.Connections[1].Reads);
        Assert.True(_session.IsConnected);
        await _session.ReadAsync(Settings(), Range(), Token);
        Assert.Equal(2, _connector.Connections.Count);
        Assert.Single(_connector.Connections[1].Reads);
    }

    [Fact(DisplayName = "PROF-42 a connection that does not open gives its reason")]
    public async Task TellsWhyNotConnected()
    {
        _connector.ConnectFailure = ConnectionFailure.ConnectTimeout;

        Assert.Equal(ConnectionFailure.ConnectTimeout, await _session.ConnectAsync(Settings(), Token));

        Assert.False(_session.IsConnected);
    }

    [Fact(DisplayName = "TCP-04 a test closes the open connection, reads holding register 0 once over a new one and closes it")]
    public async Task Tests()
    {
        await _session.ReadAsync(Settings(), Range(), Token);

        await _session.TestAsync(Settings(unit: 7), Token);

        Assert.Equal(2, _connector.Connections.Count);
        Assert.All(_connector.Connections, connection => Assert.True(connection.IsClosed));
        Assert.False(_session.IsConnected);
        var (unit, range) = Assert.Single(_connector.Connections[1].Reads);
        Assert.Equal((7, ModbusArea.HoldingRegisters, 0, 1), (unit.Value, range.Area, range.Start.Value, range.Quantity));
    }

    [Theory(DisplayName = "TCP-05 any exception but 0A and 0B proves that the device answers")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(0x0C)]
    public async Task TestAcceptsException(byte code) => Assert.IsType<TestOutcome.Succeeded>(await TestAsync(new ReadOutcome.DeviceException(code)));

    [Theory(DisplayName = "TCP-06 exceptions 0A and 0B of a gateway fail the test")]
    [InlineData(0x0A)]
    [InlineData(0x0B)]
    public async Task TestRefusesGatewayException(byte code) =>
        Assert.Equal(new TestOutcome.GatewayFailed(code), await TestAsync(new ReadOutcome.DeviceException(code)));

    [Fact(DisplayName = "TCP-07 an open connection without an answer is told apart from a connection that does not open")]
    public async Task TestTellsSilenceApart()
    {
        Assert.IsType<TestOutcome.NoAnswer>(await TestAsync(new ReadOutcome.Failed(ConnectionFailure.ResponseTimeout)));

        _connector.ConnectFailure = ConnectionFailure.ConnectTimeout;
        Assert.Equal(new TestOutcome.Failed(ConnectionFailure.ConnectTimeout), await _session.TestAsync(Settings(), Token));
    }

    private Task<TestOutcome> TestAsync(ReadOutcome answer)
    {
        _connector.Answer = _ => Task.FromResult(answer);
        return _session.TestAsync(Settings(), Token);
    }

    private static TcpSettings Settings(string host = "plc", int port = 502, int unit = 1, int timeout = 1000) => new(
        new TcpEndpoint(ServerHost.Create(host).Value!, TcpPort.Create(port).Value!),
        UnitId.Create(unit).Value!,
        ResponseTimeout.Create(timeout).Value!);

    private static ReadRange Range(int start = 0, int quantity = 1) =>
        ReadRange.Create(ModbusArea.HoldingRegisters, ModbusAddress.Create(start, AddressBase.Zero).Value!, quantity).Value!;
}
