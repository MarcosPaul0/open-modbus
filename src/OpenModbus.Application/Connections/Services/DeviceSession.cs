using System.Diagnostics;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Connections;

/// <summary>
/// Owns the connection to one device, keeps it open between reads and runs one operation at a time.
/// A second one waits for its turn, and what the user asks for goes before what repeats by itself.
/// </summary>
public sealed class DeviceSession(IModbusConnector connector) : IDisposable
{
    private const byte GatewayPathUnavailable = 0x0A;
    private const byte GatewayTargetFailed = 0x0B;

    private static readonly ReadRange _testRange =
        ReadRange.Create(ModbusArea.HoldingRegisters, ModbusAddress.Create(0, AddressBase.Zero).Value!, 1).Value!;

    private readonly CancellationTokenSource _closing = new();

    // Dispose may run while an operation is opening a connection.
    private readonly Lock _gate = new();
    private IModbusConnection? _connection;
    private readonly Turns _turns = new();
    private ConnectionSettings? _settings;
    private bool _hasAnswered;

    // A request that the user gave up and that the device may still answer. It keeps the turn until it ends.
    private Task? _abandoned;

    /// <summary>A connection was opened or closed. It may come from any thread.</summary>
    public event EventHandler? ConnectionChanged;

    /// <summary>The device answered for the first time over the open connection, also by refusing a request. It may come from any thread.</summary>
    public event EventHandler? Answering;

    public bool IsConnected => _connection is not null;

    /// <summary>Why the connection closed by itself. Null while it is open, and after the user closed it.</summary>
    public ConnectionFailure? Drop { get; private set; }

    /// <summary>Why the last attempt to open a connection failed. Null after one that worked, and after the user gave up or closed it.</summary>
    public ConnectionFailure? Refusal { get; private set; }

    /// <summary>An attempt to open a connection failed, and <see cref="Refusal"/> tells why. It may come from any thread.</summary>
    public event EventHandler? Refused;

    /// <summary>How many connections were opened so far.</summary>
    public int Opened { get; private set; }

    /// <summary>Over how many of them the device answered at least once, also by refusing a request.</summary>
    public int Answered { get; private set; }

    /// <summary>Closes any open connection and opens a new one. It sends no request, unless the device must prove that it is there.</summary>
    /// <returns>Why the connection did not open, or null when it did.</returns>
    public Task<ConnectionFailure?> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken) =>
        RunAloneAsync(
            isUser: true,
            token =>
            {
                Close(null);
                return OpenAsync(settings, settings.Rules.ProvesDevice, token);
            },
            () => ConnectionFailure.Cancelled,
            cancellationToken);

    /// <summary>Opens a connection, unless one is open already when the turn comes.</summary>
    /// <param name="isUser">Whether the user waits for it.</param>
    /// <returns>Why there is no open connection, or null when there is one.</returns>
    public Task<ConnectionFailure?> OpenIfClosedAsync(ConnectionSettings settings, bool isUser, CancellationToken cancellationToken) =>
        RunAloneAsync(
            isUser,
            token => _connection is null ? OpenAsync(settings, settings.Rules.ProvesDevice, token) : Task.FromResult<ConnectionFailure?>(null),
            () => ConnectionFailure.Cancelled,
            cancellationToken);

    /// <summary>
    /// Reads for the user, and opens the connection first when there is none. Cancelling it leaves the connection
    /// open: nothing else is sent until the device answered, so that its answer is never taken for another one.
    /// </summary>
    public Task<ReadOutcome> ReadAsync(ConnectionSettings settings, ReadRange range, CancellationToken cancellationToken) =>
        RunAloneAsync<ReadOutcome>(
            isUser: true,
            token => ReadCoreAsync(settings, range, provesDevice: settings.Rules.ProvesDevice, outlivesCancel: true, token),
            () => new ReadOutcome.Failed(ConnectionFailure.Cancelled),
            cancellationToken);

    /// <summary>Reads for the user over the open connection, and never opens one. Cancelling it leaves the connection open, too.</summary>
    /// <returns>Null when no connection is open, or when something else closed it during the read.</returns>
    public Task<ReadOutcome?> ReadIfOpenAsync(ReadRange range, CancellationToken cancellationToken) =>
        RunAloneAsync(
            isUser: true,
            async token => (await ReadIfOpenCoreAsync(range, outlivesCancel: true, token).ConfigureAwait(false))?.Outcome,
            () => new ReadOutcome.Failed(ConnectionFailure.Cancelled),
            cancellationToken);

    /// <summary>The same for the observation, which gives its turn to the user and wants to know how long the device takes.</summary>
    public Task<TimedOutcome?> ObserveAsync(ReadRange range, CancellationToken cancellationToken) =>
        RunAloneAsync(
            isUser: false,
            token => ReadIfOpenCoreAsync(range, outlivesCancel: false, token),
            () => new TimedOutcome(new ReadOutcome.Failed(ConnectionFailure.Cancelled), TimeSpan.Zero),
            cancellationToken);

    /// <summary>Opens a new connection, reads one register to prove that the device answers, and closes it.</summary>
    public Task<TestOutcome> TestAsync(ConnectionSettings settings, CancellationToken cancellationToken) =>
        RunAloneAsync<TestOutcome>(
            isUser: true,
            token => TestCoreAsync(settings, token),
            () => new TestOutcome.Failed(ConnectionFailure.Cancelled),
            cancellationToken);

    /// <summary>Closes the connection, also under a request that the user gave up.</summary>
    public void Disconnect()
    {
        // In this order, because the turn is over before the request is forgotten.
        if (_abandoned is null && _turns.IsTaken)
        {
            throw new InvalidOperationException("An operation is running. Cancel it instead.");
        }

        Close(null);
    }

    /// <summary>Safe at any moment. It does not wait for the running operation.</summary>
    public void Dispose()
    {
        _closing.Cancel();
        Close(null);
    }

    /// <param name="cancelled">What to do and to answer when the user gives up before the turn comes.</param>
    private async Task<T> RunAloneAsync<T>(bool isUser, Func<CancellationToken, Task<T>> operation, Func<T> cancelled, CancellationToken cancellationToken)
    {
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closing.Token);
        IDisposable turn;
        try
        {
            turn = await _turns.EnterAsync(isUser, either.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return cancelled();
        }

        try
        {
            return await operation(either.Token).ConfigureAwait(false);
        }
        finally
        {
            if (_abandoned is { } request)
            {
                _ = LeaveAfterAsync(request, turn);
            }
            else
            {
                turn.Dispose();
            }
        }
    }

    private async Task LeaveAfterAsync(Task request, IDisposable turn)
    {
        await request.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        turn.Dispose();

        // The next one that has the turn may have been given up already.
        _ = Interlocked.CompareExchange(ref _abandoned, null, request);
    }

    /// <param name="outlivesCancel">Whether the request goes on, without anyone who waits for it, when the user cancels.</param>
    private async Task<ReadOutcome> ReadCoreAsync(ConnectionSettings settings, ReadRange range, bool provesDevice, bool outlivesCancel, CancellationToken cancellationToken)
    {
        if (_settings?.HasSameTarget(settings) != true)
        {
            Close(null);
        }
        else if (_connection is { HasUnexpectedData: true })
        {
            Close(ConnectionFailure.MalformedResponse);
        }

        if (_connection is null && await OpenAsync(settings, provesDevice, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return new ReadOutcome.Failed(refused);
        }

        // Dispose may have closed it meanwhile.
        if (_connection is not { } connection)
        {
            return new ReadOutcome.Failed(ConnectionFailure.Cancelled);
        }

        return (await AskAsync(connection, settings, range, outlivesCancel, cancellationToken).ConfigureAwait(false)).Answer.Outcome;
    }

    private async Task<TimedOutcome?> ReadIfOpenCoreAsync(ReadRange range, bool outlivesCancel, CancellationToken cancellationToken)
    {
        IModbusConnection? connection;
        ConnectionSettings? settings;
        lock (_gate)
        {
            (connection, settings) = (_connection, _settings);
        }

        if (connection is null || settings is null)
        {
            return null;
        }

        if (connection.HasUnexpectedData)
        {
            return Close(ConnectionFailure.MalformedResponse) ? new(new ReadOutcome.Failed(ConnectionFailure.MalformedResponse), TimeSpan.Zero) : null;
        }

        var (answer, isCause) = await AskAsync(connection, settings, range, outlivesCancel, cancellationToken).ConfigureAwait(false);
        return isCause ? answer : null;
    }

    /// <summary>Sends a request and does to the connection what its end asks for.</summary>
    /// <returns>The answer, and whether it is of this request: one also fails when the user closes the connection under it.</returns>
    private async Task<(TimedOutcome Answer, bool IsCause)> AskAsync(
        IModbusConnection connection, ConnectionSettings settings, ReadRange range, bool outlivesCancel, CancellationToken cancellationToken)
    {
        var request = FinishAsync();
        if (!outlivesCancel)
        {
            return await request.ConfigureAwait(false);
        }

        try
        {
            return await request.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _abandoned = request;
            return (new(new ReadOutcome.Failed(ConnectionFailure.Cancelled), TimeSpan.Zero), true);
        }

        async Task<(TimedOutcome, bool)> FinishAsync()
        {
            var answer = await RequestAsync(connection, settings, range, outlivesCancel ? _closing.Token : cancellationToken, cancellationToken).ConfigureAwait(false);
            if (answer.Outcome is ReadOutcome.Failed(var failure))
            {
                // A late response would otherwise become the answer to the next request.
                return (answer, Close(failure));
            }

            CountAnswer();
            return (answer, true);
        }
    }

    /// <summary>Sends a request, and again when its answer is lost and the kind of connection expects that to happen.</summary>
    /// <returns>How the last attempt ended, and the time of that one alone.</returns>
    /// <param name="cancellationToken">Ends the request that is running.</param>
    /// <param name="wanted">Cancelled when nobody wants the answer any more, and then it is not repeated.</param>
    private static async Task<TimedOutcome> RequestAsync(
        IModbusConnection connection, ConnectionSettings settings, ReadRange range, CancellationToken cancellationToken, CancellationToken wanted)
    {
        for (var left = settings.Rules.Repetitions; ; left--)
        {
            var answer = await connection.ReadAsync(settings.Unit, range, settings.Timeout, cancellationToken).ConfigureAwait(false);
            if (left == 0 || wanted.IsCancellationRequested || answer.Outcome is not ReadOutcome.Failed(ConnectionFailure.ResponseTimeout or ConnectionFailure.MalformedResponse))
            {
                return answer;
            }
        }
    }

    /// <returns>Why the connection did not open, or null when it is open and kept.</returns>
    /// <param name="provesDevice">Whether the device must answer before the connection counts as open.</param>
    private async Task<ConnectionFailure?> OpenAsync(ConnectionSettings settings, bool provesDevice, CancellationToken cancellationToken)
    {
        ConnectionFailure? failure = ConnectionFailure.Other;
        try
        {
            failure = await TryOpenAsync(settings, provesDevice, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // Also when it ends in a way that nobody foresaw.
            Refusal = failure is ConnectionFailure.Cancelled || cancellationToken.IsCancellationRequested ? null : failure;
            if (Refusal is not null)
            {
                Refused?.Invoke(this, EventArgs.Empty);
            }
        }

        return failure;
    }

    private async Task<ConnectionFailure?> TryOpenAsync(ConnectionSettings settings, bool provesDevice, CancellationToken cancellationToken)
    {
        switch (await connector.ConnectAsync(settings, cancellationToken).ConfigureAwait(false))
        {
            case ConnectOutcome.Failed(var failure):
                return failure;
            case ConnectOutcome.Opened(var opened):
                var isKept = false;
                try
                {
                    if (provesDevice && await ProveAsync(opened, settings, cancellationToken).ConfigureAwait(false) is { } silence)
                    {
                        return silence;
                    }

                    isKept = TryKeep(opened, settings);
                    if (isKept && provesDevice)
                    {
                        CountAnswer();
                    }

                    return isKept ? null : ConnectionFailure.Cancelled;
                }
                finally
                {
                    if (!isKept)
                    {
                        opened.Dispose();
                    }
                }

            default:
                throw new UnreachableException();
        }
    }

    /// <returns>Why the device cannot be used, or null when it answered, also by refusing the address.</returns>
    private static async Task<ConnectionFailure?> ProveAsync(IModbusConnection connection, ConnectionSettings settings, CancellationToken cancellationToken) =>
        (await RequestAsync(connection, settings, _testRange, cancellationToken, cancellationToken).ConfigureAwait(false)).Outcome switch
        {
            ReadOutcome.Failed(var failure) => failure,
            ReadOutcome.DeviceException(GatewayPathUnavailable or GatewayTargetFailed) => ConnectionFailure.DeviceUnreachable,
            _ => null,
        };

    private async Task<TestOutcome> TestCoreAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        Close(null);
        try
        {
            return await ReadCoreAsync(settings, _testRange, provesDevice: false, outlivesCancel: false, cancellationToken).ConfigureAwait(false) switch
            {
                ReadOutcome.Values => new TestOutcome.Succeeded(),
                ReadOutcome.DeviceException(GatewayPathUnavailable or GatewayTargetFailed) gateway => new TestOutcome.GatewayFailed(gateway.Code),
                ReadOutcome.DeviceException => new TestOutcome.Succeeded(),
                ReadOutcome.Failed(ConnectionFailure.ResponseTimeout) => new TestOutcome.NoAnswer(),
                ReadOutcome.Failed(var failure) => new TestOutcome.Failed(failure),
                _ => throw new UnreachableException(),
            };
        }
        finally
        {
            Close(null);
        }
    }

    private bool TryKeep(IModbusConnection connection, ConnectionSettings settings)
    {
        lock (_gate)
        {
            if (_closing.IsCancellationRequested)
            {
                return false;
            }

            (_connection, _settings, Drop) = (connection, settings, null);
            (Opened, _hasAnswered) = (Opened + 1, false);
        }

        ConnectionChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void CountAnswer()
    {
        lock (_gate)
        {
            if (_hasAnswered)
            {
                return;
            }

            (Answered, _hasAnswered) = (Answered + 1, true);
        }

        Answering?.Invoke(this, EventArgs.Empty);
    }

    /// <param name="cause">Why the connection is of no use any more, or null when nothing went wrong with it.</param>
    /// <returns>Whether there was a connection to close.</returns>
    private bool Close(ConnectionFailure? cause)
    {
        IModbusConnection closed;
        lock (_gate)
        {
            if (_connection is null)
            {
                // The user leaves a connection that had dropped.
                (Drop, Refusal) = cause is null ? (null, null) : (Drop, Refusal);
                return false;
            }

            closed = _connection;
            (_connection, _settings, Drop) = (null, null, cause);
        }

        // A pending read ends with this, and by then it must see that it is not the cause.
        closed.Dispose();

        ConnectionChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
