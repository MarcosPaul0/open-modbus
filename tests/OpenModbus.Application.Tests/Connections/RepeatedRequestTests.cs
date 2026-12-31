using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Connections;

public sealed class RepeatedRequestTests
{
    private static readonly ReadRange _range = ReadRange.Create(ModbusArea.InputRegisters, ModbusAddress.Create(40, AddressBase.Zero).Value!, 2).Value!;

    private readonly FakeConnector _connector = new();
    private readonly DeviceSession _session;

    public RepeatedRequestTests() => _session = new DeviceSession(_connector);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private FakeConnection Connection => Assert.Single(_connector.Connections);

    [Theory(DisplayName = "RTU-31 RTU-32 a request that is answered at the second or the third time gives its value, and the connection stays")]
    [InlineData(ConnectionFailure.ResponseTimeout, 1)]
    [InlineData(ConnectionFailure.ResponseTimeout, 2)]
    [InlineData(ConnectionFailure.MalformedResponse, 1)]
    [InlineData(ConnectionFailure.MalformedResponse, 2)]
    public async Task RepeatsUntilAnswer(ConnectionFailure failure, int lost)
    {
        await ConnectAsync();
        var changes = 0;
        _session.ConnectionChanged += (_, _) => changes++;
        Answer([.. Enumerable.Repeat(Failed(failure), lost), new ReadOutcome.Values([7, 8])]);

        var answer = await _session.ObserveAsync(_range, Token);

        Assert.Equal<ushort>([7, 8], Assert.IsType<ReadOutcome.Values>(answer!.Outcome).Items);
        Assert.Equal(Enumerable.Repeat(_range, lost + 1), Connection.Reads.Select(read => read.Range));
        Assert.True(_session.IsConnected);
        Assert.Equal(0, changes);
    }

    [Fact(DisplayName = "RTU-31 RTU-35 after the third failure the read fails with the last reason, and the port is closed")]
    public async Task FailsAfterThird()
    {
        await ConnectAsync();
        Answer(Failed(ConnectionFailure.ResponseTimeout), Failed(ConnectionFailure.ResponseTimeout), Failed(ConnectionFailure.MalformedResponse), new ReadOutcome.Values([1, 1]));

        Assert.Equal(Failed(ConnectionFailure.MalformedResponse), (await _session.ObserveAsync(_range, Token))!.Outcome);

        Assert.Equal(3, Connection.Reads.Count);
        Assert.True(Connection.IsClosed);
        Assert.Equal(ConnectionFailure.MalformedResponse, _session.Drop);
    }

    [Fact(DisplayName = "RTU-29 RTU-31 an exception, a port that disappears and a cancelled read are not repeated")]
    public async Task RepeatsNothingElse()
    {
        foreach (var outcome in new[] { new ReadOutcome.DeviceException(2), Failed(ConnectionFailure.PortLost), Failed(ConnectionFailure.Cancelled) })
        {
            _connector.Connections.Clear();
            Answer(new ReadOutcome.Values([0]));
            Assert.Null(await _session.ConnectAsync(SerialSamples.Settings(), Token));
            Connection.Reads.Clear();
            Answer(outcome, new ReadOutcome.Values([1, 1]));

            Assert.Equal(outcome, await _session.ReadAsync(SerialSamples.Settings(), _range, Token));

            Assert.Single(Connection.Reads);
        }
    }

    [Fact(DisplayName = "RTU-31 also the request that proves the device, and the one of a test, are repeated")]
    public async Task RepeatsProof()
    {
        Answer(Failed(ConnectionFailure.MalformedResponse), Failed(ConnectionFailure.ResponseTimeout), new ReadOutcome.Values([0]));
        Assert.Null(await _session.ConnectAsync(SerialSamples.Settings(), Token));
        Assert.Equal(3, Connection.Reads.Count);
        _connector.Connections.Clear();

        Answer(Failed(ConnectionFailure.ResponseTimeout), Failed(ConnectionFailure.ResponseTimeout), Failed(ConnectionFailure.ResponseTimeout));
        Assert.IsType<TestOutcome.NoAnswer>(await _session.TestAsync(SerialSamples.Settings(), Token));
        Assert.Equal(3, Connection.Reads.Count);
    }

    [Fact(DisplayName = "RTU-22 RTU-31 another request waits until the repetitions end")]
    public async Task KeepsTurn()
    {
        await ConnectAsync();
        var first = new TaskCompletionSource<ReadOutcome>();
        Queue<Task<ReadOutcome>> answers = new([first.Task, Task.FromResult<ReadOutcome>(new ReadOutcome.Values([1, 2])), Task.FromResult<ReadOutcome>(new ReadOutcome.Values([3]))]);
        _connector.Answer = _ => answers.Dequeue();
        var other = ReadRange.Create(ModbusArea.Coils, ModbusAddress.Create(0, AddressBase.Zero).Value!, 1).Value!;
        var observed = _session.ObserveAsync(_range, Token);
        var asked = _session.ReadIfOpenAsync(other, Token);

        first.SetResult(Failed(ConnectionFailure.ResponseTimeout));
        await Task.WhenAll(observed, asked);

        Assert.Equal([_range, _range, other], Connection.Reads.Select(read => read.Range));
    }

    [Fact(DisplayName = "RTU-31 a request over TCP is not repeated")]
    public async Task TcpDoesNotRepeat()
    {
        Answer(Failed(ConnectionFailure.ResponseTimeout), new ReadOutcome.Values([1, 1]));
        var tcp = new TcpSettings(new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!);

        Assert.Equal(Failed(ConnectionFailure.ResponseTimeout), await _session.ReadAsync(tcp, _range, Token));

        Assert.Single(Connection.Reads);
    }

    private static ReadOutcome Failed(ConnectionFailure failure) => new ReadOutcome.Failed(failure);

    private void Answer(params ReadOutcome[] outcomes)
    {
        Queue<ReadOutcome> left = new(outcomes);
        _connector.Answer = _ => Task.FromResult(left.Dequeue());
    }

    private async Task ConnectAsync()
    {
        Assert.Null(await _session.ConnectAsync(SerialSamples.Settings(), Token));
        Connection.Reads.Clear();
    }
}
