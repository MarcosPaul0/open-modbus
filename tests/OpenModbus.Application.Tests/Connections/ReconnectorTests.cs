using OpenModbus.Application.Connections;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Connections;

public sealed class ReconnectorTests : IAsyncLifetime
{
    private static readonly TcpSettings _settings = new(
        new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!),
        UnitId.Create(1).Value!,
        ResponseTimeout.Create(1000).Value!);

    private static readonly ReadRange _range = ReadRange.Create(ModbusArea.HoldingRegisters, ModbusAddress.Create(0, AddressBase.Zero).Value!, 1).Value!;

    private static readonly ProfileName _name = ProfileName.Create("Boiler").Value!;

    private readonly CountingConnector _connector = new();
    private readonly ObservedTime _time = new();
    private readonly RecordingLog _log = new();
    private readonly SemaphoreSlim _changed = new(0);
    private readonly DeviceSession _session;
    private readonly Reconnector _reconnector;

    public ReconnectorTests()
    {
        _session = new DeviceSession(_connector);
        _reconnector = new(_session, _time, _log);
        _log.Written += (_, _) => _changed.Release();
        _reconnector.Changed += (_, _) => _changed.Release();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _session.ConnectAsync(_settings, Token);
        _reconnector.Start(new(ProfileId.New(), _name, _settings));
        _connector.Attempts = 0;
    }

    public async ValueTask DisposeAsync()
    {
        await _reconnector.StopAsync();
        _reconnector.Dispose();
        _session.Dispose();
    }

    [Fact(DisplayName = "LIVE-01 a drop is followed by attempts after 1, 2, 4, 8, 16 and then 30 s")]
    public async Task WaitsLonger()
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();

        foreach (var (index, seconds) in new[] { 1, 2, 4, 8, 16, 30, 30 }.Index())
        {
            await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, LastFailure(index), index + 1, seconds));
            await _time.PassAsync(TimeSpan.FromSeconds(seconds) - TimeSpan.FromMilliseconds(1));
            await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, LastFailure(index), index + 1, 1));
            Assert.Equal(index, _connector.Attempts);
            await _time.PassAsync(TimeSpan.FromMilliseconds(1));
        }

        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, ConnectionFailure.Refused, 8, 30));
        Assert.Equal(7, _connector.Attempts);
    }

    [Fact(DisplayName = "LIVE-04 the seconds left are counted down, and an attempt that runs has none")]
    public async Task CountsDown()
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();
        await FailAsync(seconds: 1);
        await UntilAsync(Waiting(attempt: 2, seconds: 2));
        await _time.PassAsync(TimeSpan.FromSeconds(1));
        await UntilAsync(Waiting(attempt: 2, seconds: 1));

        var opening = new TaskCompletionSource();
        _connector.Opening = opening.Task;
        await _time.PassAsync(TimeSpan.FromSeconds(1));
        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, ConnectionFailure.Refused, 2, SecondsLeft: null));
        opening.SetResult();
        await UntilAsync(Waiting(attempt: 3, seconds: 4));
    }

    [Fact(DisplayName = "BACK-60 after 20 attempts that fail the others come every 30 s, without a limit, and the connection still opens")]
    public async Task NeverGivesUp()
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();
        await FailAsync(100);

        await UntilAsync(Waiting(attempt: 101, seconds: 30));
        Assert.Equal(100, _connector.Attempts);
        _connector.Failure = null;
        await _time.PassAsync(TimeSpan.FromSeconds(30));
        await UntilAsync(new ConnectionStatus.Connected());
    }

    [Fact(DisplayName = "LIVE-03 an answer starts the waits and the count again")]
    public async Task StartsOverAfterAnswer()
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();
        await FailAsync(3);
        await UntilAsync(Waiting(attempt: 4, seconds: 8));
        _connector.Failure = null;
        await _time.PassAsync(TimeSpan.FromSeconds(8));
        await UntilAsync(new ConnectionStatus.Connected());

        _connector.Answer = new ReadOutcome.DeviceException(2);
        Assert.IsType<ReadOutcome.DeviceException>((await _session.ObserveAsync(_range, Token))?.Outcome);
        await DropAsync();

        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, null, 1, 1));
    }

    [Fact(DisplayName = "LIVE-03 connections that open and drop without an answer go on with the longer waits and the same count")]
    public async Task GoesOnWithoutAnswer()
    {
        await DropAsync();
        for (var attempt = 1; attempt <= 20; attempt++)
        {
            await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, null, attempt, (int)ReconnectionWaits.Wait(attempt).TotalSeconds));
            await _time.PassAsync(ReconnectionWaits.Wait(attempt));
            await UntilAsync(new ConnectionStatus.Connected());
            await DropAsync();
        }

        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, null, 21, 30));
    }

    [Fact(DisplayName = "LIVE-05 the user can try at once, and an attempt that fails counts and goes on with the next wait")]
    public async Task TriesAtOnce()
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();
        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, null, 1, 1));

        await _reconnector.ReconnectNowAsync();

        Assert.Equal(1, _connector.Attempts);
        await UntilAsync(Waiting(attempt: 2, seconds: 2));
        _connector.Failure = null;
        await _reconnector.ReconnectNowAsync();
        Assert.Equal(new ConnectionStatus.Connected(), _reconnector.Status);
        Assert.Equal(2, _connector.Attempts);
    }

    [Fact(DisplayName = "BACK-62 after 20 attempts the user still tries at once, and when that fails the count and the wait of 30 s go on")]
    public async Task GoesOnAfterUser()
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();
        await FailAsync(20);
        await UntilAsync(Waiting(attempt: 21, seconds: 30));

        await _reconnector.ReconnectNowAsync();
        Assert.Equal(21, _connector.Attempts);
        await UntilAsync(Waiting(attempt: 22, seconds: 30));

        await FailAsync(19);
        await UntilAsync(Waiting(attempt: 41, seconds: 30));
        Assert.Equal(40, _connector.Attempts);
    }

    [Fact(DisplayName = "LIVE-03 BACK-60 a one-off read opens the connection after 20 attempts, and a later drop starts the waits and the count again")]
    public async Task ReadOpensAgain()
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();
        await FailAsync(20);
        await UntilAsync(Waiting(attempt: 21, seconds: 30));

        await _session.ReadAsync(_settings, _range, Token);
        Assert.Equal(Waiting(attempt: 21, seconds: 30), _reconnector.Status);
        _connector.Failure = null;
        await _session.ReadAsync(_settings, _range, Token);
        Assert.Equal(new ConnectionStatus.Connected(), _reconnector.Status);

        await DropAsync();
        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, null, 1, 1));
    }

    [Fact(DisplayName = "LIVE-05 a one-off read that opened the connection is not closed by the attempt that waited behind it")]
    public async Task KeepsTheConnectionOfTheUser()
    {
        await DropAsync();
        var opening = new TaskCompletionSource();
        _connector.Opening = opening.Task;
        var read = _session.ReadAsync(_settings, _range, Token);
        var asked = _reconnector.ReconnectNowAsync();

        opening.SetResult();
        await read;
        await asked;

        Assert.Equal(1, _connector.Attempts);
        Assert.True(_session.IsConnected);
    }

    [Fact(DisplayName = "LIVE-08 leaving ends the wait, and nothing contacts the server afterwards")]
    public async Task StopsWaiting()
    {
        await DropAsync();

        await _reconnector.StopAsync();
        _time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(0, _connector.Attempts);
        Assert.False(_session.IsConnected);
    }

    [Fact(DisplayName = "LIVE-08 leaving ends an attempt that nobody answers")]
    public async Task StopsAttempt()
    {
        await DropAsync();
        _connector.Opening = new TaskCompletionSource().Task;
        var asked = _reconnector.ReconnectNowAsync();
        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, null, 1, SecondsLeft: null));

        await _reconnector.StopAsync();
        await asked;

        Assert.False(_session.IsConnected);
    }

    [Fact(DisplayName = "LIVE-02 an attempt that ends in an unforeseen way counts as a failed one")]
    public async Task SurvivesUnforeseenError()
    {
        _connector.Error = new InvalidOperationException();
        await DropAsync();

        await _reconnector.ReconnectNowAsync();

        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, ConnectionFailure.Other, 2, 2));
    }

    [Fact(DisplayName = "LIVE-04 a drop because of data that nobody asked for has its cause")]
    public async Task TellsUnexpectedData()
    {
        _connector.Last!.HasUnexpectedData = true;
        _connector.Failure = ConnectionFailure.Refused;

        await _session.ReadAsync(_settings, _range, Token);

        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.MalformedResponse, null, 1, 1));
    }

    [Fact(DisplayName = "LIVE-60 LIVE-61 a drop, the first failure, another reason and the reopening are in the log, and a repeated reason is not")]
    public async Task LogsReopening()
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();
        await FailAsync(3);
        _connector.Failure = ConnectionFailure.ConnectTimeout;
        await FailAsync(2);
        _connector.Failure = null;
        await _time.PassAsync(TimeSpan.FromSeconds(30));

        await UntilAsync(() => _log.Entries.Count == 4);
        Assert.Equal(
            [
                new LogEntry.Dropped(_name, _settings, ConnectionFailure.ClosedByServer),
                new LogEntry.AttemptFailed(_name, _settings, ConnectionFailure.Refused),
                new LogEntry.AttemptFailed(_name, _settings, ConnectionFailure.ConnectTimeout),
                new LogEntry.Reopened(_name, _settings, Attempts: 6),
            ],
            _log.Entries);
    }

    [Fact(DisplayName = "LIVE-60 BACK-60 only the return to the list ends the attempts in the log, however many were made")]
    public async Task LogsOnlyReturn()
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();
        await FailAsync(20);
        Assert.Equal(2, _log.Entries.Count);
        await _reconnector.StopAsync();

        Assert.Equal(new LogEntry.AttemptsEnded(_name, _settings, 20), _log.Entries[^1]);
        Assert.Equal(3, _log.Entries.Count);
    }

    [Theory(DisplayName = "LIVE-60 the end of the attempts by the return to the list is in the log, with how many were made")]
    [InlineData(0)]
    [InlineData(2)]
    public async Task LogsReturn(int attempts)
    {
        _connector.Failure = ConnectionFailure.Refused;
        await DropAsync();
        await FailAsync(attempts);

        await _reconnector.StopAsync();

        Assert.Equal(new LogEntry.AttemptsEnded(_name, _settings, attempts), _log.Entries[^1]);
    }

    [Fact(DisplayName = "RTU-35 RTU-36 RTU-37 over a serial port an attempt that opens it counts as failed until the device answers")]
    public async Task ProvesDevice()
    {
        await _reconnector.StopAsync();
        var line = SerialSamples.Settings();
        Assert.Null(await _session.ConnectAsync(line, Token));
        _reconnector.Start(new(ProfileId.New(), _name, line));
        _connector.Attempts = 0;
        _connector.Answer = new ReadOutcome.Failed(ConnectionFailure.ResponseTimeout);
        List<ConnectionStatus> seen = [];
        _reconnector.Changed += (_, _) => seen.Add(_reconnector.Status);

        await _session.ObserveAsync(_range, Token);
        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ResponseTimeout, null, 1, 1));
        await _reconnector.ReconnectNowAsync();

        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ResponseTimeout, ConnectionFailure.ResponseTimeout, 2, 2));
        Assert.DoesNotContain(new ConnectionStatus.Connected(), seen);
        Assert.Equal(1, _connector.Attempts);
        _connector.Answer = new ReadOutcome.DeviceException(2);
        await _reconnector.ReconnectNowAsync();
        await UntilAsync(new ConnectionStatus.Connected());
        await UntilAsync(() => _log.Entries.Count == 3);
        Assert.Equal(
            [
                new LogEntry.Dropped(_name, line, ConnectionFailure.ResponseTimeout),
                new LogEntry.AttemptFailed(_name, line, ConnectionFailure.ResponseTimeout),
                new LogEntry.Reopened(_name, line, Attempts: 2),
            ],
            _log.Entries);
    }

    [Fact(DisplayName = "LIVE-60 leaving an open connection writes nothing")]
    public async Task LogsNothingWhenOpen()
    {
        await _reconnector.StopAsync();

        Assert.Empty(_log.Entries);
    }

    [Fact(DisplayName = "BACK-44 a connection that is not open yet is tried at once and then after 1 and 2 s, without a cause, and only its failures are in the log")]
    public async Task OpensClosedConnection()
    {
        await StartClosedAsync(ConnectionFailure.Refused);

        await UntilAsync(new ConnectionStatus.Reconnecting(Cause: null, ConnectionFailure.Refused, Attempt: 2, SecondsLeft: 1));
        Assert.Equal(1, _connector.Attempts);
        await FailAsync(seconds: 1);
        await UntilAsync(new ConnectionStatus.Reconnecting(Cause: null, ConnectionFailure.Refused, Attempt: 3, SecondsLeft: 2));
        _connector.Failure = null;
        await _time.PassAsync(TimeSpan.FromSeconds(2));
        await UntilAsync(new ConnectionStatus.Connected());

        await UntilAsync(() => _log.Entries.Count == 2);
        Assert.Equal([new LogEntry.AttemptFailed(_name, _settings, ConnectionFailure.Refused), new LogEntry.Reopened(_name, _settings, Attempts: 3)], _log.Entries);

        // From now on it is like any other, and its first drop is in the log.
        await DropAsync();
        await UntilAsync(new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, LastFailure: null, Attempt: 4, SecondsLeft: 4));
        await UntilAsync(() => _log.Entries.Count == 3);
        Assert.Equal(new LogEntry.Dropped(_name, _settings, ConnectionFailure.ClosedByServer), _log.Entries[^1]);
    }

    [Fact(DisplayName = "BACK-43 a connection that opens at the first attempt leaves nothing in the log")]
    public async Task OpensAtOnce()
    {
        await StartClosedAsync(failure: null);

        await UntilAsync(new ConnectionStatus.Connected());
        await _reconnector.StopAsync();

        Assert.Equal(1, _connector.Attempts);
        Assert.Empty(_log.Entries);
    }

    /// <summary>Starts over as after a start by the system, with no connection open.</summary>
    private async Task StartClosedAsync(ConnectionFailure? failure)
    {
        await _reconnector.StopAsync();
        _session.Disconnect();
        _connector.Failure = failure;
        _reconnector.Start(new(ProfileId.New(), _name, _settings), isOpen: false);
    }

    private static ConnectionFailure? LastFailure(int attempts) => attempts == 0 ? null : ConnectionFailure.Refused;

    private static ConnectionStatus Waiting(int attempt, int seconds) =>
        new ConnectionStatus.Reconnecting(ConnectionFailure.ClosedByServer, ConnectionFailure.Refused, attempt, seconds);

    /// <summary>Makes the open connection fail in a read.</summary>
    private async Task DropAsync()
    {
        var before = _connector.Answer;
        _connector.Answer = new ReadOutcome.Failed(ConnectionFailure.ClosedByServer);
        await _session.ObserveAsync(_range, Token);
        _connector.Answer = before;
    }

    /// <summary>Lets that many attempts fail, each one after its whole wait.</summary>
    private async Task FailAsync(int count = 1, int seconds = 30)
    {
        for (var i = 0; i < count; i++)
        {
            var before = _connector.Attempts;
            await _time.PassAsync(TimeSpan.FromSeconds(seconds));
            await UntilAsync(() => _connector.Attempts == before + 1 && _reconnector.Status is ConnectionStatus.Reconnecting { SecondsLeft: not null });
        }
    }

    private Task UntilAsync(ConnectionStatus expected) => UntilAsync(() => _reconnector.Status == expected);

    private async Task UntilAsync(Func<bool> isTrue)
    {
        while (!isTrue())
        {
            Assert.True(await _changed.WaitAsync(TimeSpan.FromSeconds(10), Token), $"It stayed {_reconnector.Status}.");
        }
    }

    private sealed class CountingConnector : IModbusConnector
    {
        public int Attempts { get; set; }

        public ConnectionFailure? Failure { get; set; }

        public Exception? Error { get; set; }

        public Task Opening { get; set; } = Task.CompletedTask;

        public ReadOutcome Answer { get; set; } = new ReadOutcome.Values([0]);

        public Connection? Last { get; private set; }

        public async Task<ConnectOutcome> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken)
        {
            Attempts++;
            try
            {
                await Opening.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return new ConnectOutcome.Failed(ConnectionFailure.Cancelled);
            }

            return Error is not null ? throw Error
                : Failure is { } failure ? new ConnectOutcome.Failed(failure)
                : new ConnectOutcome.Opened(Last = new(this));
        }
    }

    private sealed class Connection(CountingConnector connector) : IModbusConnection
    {
        public bool HasUnexpectedData { get; set; }

        public Task<TimedOutcome> ReadAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken) =>
            Task.FromResult(new TimedOutcome(connector.Answer, TimeSpan.Zero));

        public void Dispose()
        {
        }
    }
}
