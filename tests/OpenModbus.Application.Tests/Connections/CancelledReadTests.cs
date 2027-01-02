using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Connections;

public sealed class CancelledReadTests : IDisposable
{
    private readonly FakeConnector _connector = new();
    private readonly ScriptedDevice _device;
    private readonly DeviceSession _session;
    private readonly CancellationTokenSource _stop = new();

    public CancelledReadTests()
    {
        _session = new DeviceSession(_connector);
        _device = new(_connector);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ReadOutcome Cancelled => new ReadOutcome.Failed(ConnectionFailure.Cancelled);

    private FakeConnection Connection => Assert.Single(_connector.Connections);

    public void Dispose()
    {
        _stop.Dispose();
        _session.Dispose();
    }

    [Theory(DisplayName = "ALERT-46 ALERT-47 a cancelled request ends for the user at once, and the next one goes only after its answer, which nobody sees")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KeepsConnection(bool isOneOff)
    {
        await _session.ConnectAsync(Tcp(), Token);
        var read = isOneOff ? _session.ReadAsync(Tcp(), Range(1), _stop.Token) : ReadIfOpenAsync();
        var request = await _device.NextAsync();

        await _stop.CancelAsync();

        Assert.Equal(Cancelled, await read);
        Assert.True(_session.IsConnected);
        Assert.Null(_session.Drop);
        var observed = _session.ObserveAsync(Range(2), Token);
        Assert.False(_device.HasRequest);

        request.Reply(new ReadOutcome.Values([111]));
        Assert.Equal(2, await _device.AnswerAsync(222));
        Assert.Equal<ushort>([222], Assert.IsType<ReadOutcome.Values>((await observed)!.Outcome).Items);
        Assert.False(Connection.IsClosed);
        Assert.Equal(1, _session.Answered);

        async Task<ReadOutcome> ReadIfOpenAsync() => (await _session.ReadIfOpenAsync(Range(1), _stop.Token))!;
    }

    [Theory(DisplayName = "ALERT-48 a cancelled request that the device does not answer is a drop with its own cause, and is not repeated over RTU")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SilenceIsDrop(bool isSerial)
    {
        ConnectionSettings settings = isSerial ? SerialSamples.Settings() : Tcp();
        var opening = _session.ConnectAsync(settings, Token);
        if (isSerial)
        {
            await _device.AnswerAsync(0);
        }

        await opening;
        Connection.Reads.Clear();
        var read = _session.ReadAsync(settings, Range(1), _stop.Token);
        var request = await _device.NextAsync();
        await _stop.CancelAsync();
        await read;
        var dropped = new TaskCompletionSource();
        _session.ConnectionChanged += (_, _) => dropped.TrySetResult();

        request.Reply(new ReadOutcome.Failed(ConnectionFailure.ResponseTimeout));
        await dropped.Task.WaitAsync(Token);

        Assert.Equal(ConnectionFailure.ResponseTimeout, _session.Drop);
        Assert.False(_session.IsConnected);
        Assert.Single(Connection.Reads);
    }

    [Fact(DisplayName = "ALERT-49 leaving while a cancelled request waits closes the connection at once, and is not a drop")]
    public async Task LeavesAtOnce()
    {
        await _session.ConnectAsync(Tcp(), Token);
        var read = _session.ReadAsync(Tcp(), Range(1), _stop.Token);
        await _device.NextAsync();
        await _stop.CancelAsync();
        await read;

        _session.Disconnect();

        Assert.True(Connection.IsClosed);
        Assert.False(_session.IsConnected);
        Assert.Null(_session.Drop);

        // What the old request ends with must not touch the next connection.
        Assert.Null(await _session.ConnectAsync(Tcp(), Token));
        Assert.True(_session.IsConnected);
        Assert.False(_connector.Connections[1].IsClosed);
    }

    [Fact(DisplayName = "ALERT-49 the end of the application closes the connection under a cancelled request")]
    public async Task EndsApplication()
    {
        await _session.ConnectAsync(Tcp(), Token);
        var read = _session.ReadAsync(Tcp(), Range(1), _stop.Token);
        await _device.NextAsync();
        await _stop.CancelAsync();
        await read;

        _session.Dispose();

        Assert.True(Connection.IsClosed);
        Assert.Null(_session.Drop);
    }

    private static TcpSettings Tcp() =>
        new(new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!);

    private static ReadRange Range(int start) => ReadRange.Create(ModbusArea.HoldingRegisters, ModbusAddress.Create(start, AddressBase.Zero).Value!, 1).Value!;
}
