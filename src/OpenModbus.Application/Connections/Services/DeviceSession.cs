using System.Diagnostics;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Connections;

/// <summary>
/// Owns the connection to one device, keeps it open between reads and runs one operation at a time.
/// A second one waits for its turn, and what the user asks for goes before what repeats by itself.
/// </summary>
public sealed class DeviceSession(IModbusConnector connector, TimeProvider time) : IDisposable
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
    private TcpSettings? _settings;
    private bool _hasAnswered;

    /// <summary>A connection was opened or closed. It may come from any thread.</summary>
    public event EventHandler? ConnectionChanged;

    public bool IsConnected => _connection is not null;

    /// <summary>Why the connection closed by itself. Null while it is open, and after the user closed it.</summary>
    public ConnectionFailure? Drop { get; private set; }

    /// <summary>How many connections were opened so far.</summary>
    public int Opened { get; private set; }

    /// <summary>Over how many of them the device answered at least once, also by refusing a request.</summary>
    public int Answered { get; private set; }

    /// <summary>Closes any open connection and opens a new one. It sends no request.</summary>
    /// <returns>Why the connection did not open, or null when it did.</returns>
    public Task<ConnectionFailure?> ConnectAsync(TcpSettings settings, CancellationToken cancellationToken) =>
        RunAloneAsync(
            isUser: true,
            token =>
            {
                Close(null);
                return OpenAsync(settings, token);
            },
            () => ConnectionFailure.Cancelled,
            cancellationToken);

    /// <summary>Opens a connection, unless one is open already when the turn comes.</summary>
    /// <param name="isUser">Whether the user waits for it.</param>
    /// <returns>Why there is no open connection, or null when there is one.</returns>
    public Task<ConnectionFailure?> OpenIfClosedAsync(TcpSettings settings, bool isUser, CancellationToken cancellationToken) =>
        RunAloneAsync(
            isUser,
            token => _connection is null ? OpenAsync(settings, token) : Task.FromResult<ConnectionFailure?>(null),
            () => ConnectionFailure.Cancelled,
            cancellationToken);

    /// <summary>Reads for the user, and opens the connection first when there is none.</summary>
    public Task<ReadOutcome> ReadAsync(TcpSettings settings, ReadRange range, CancellationToken cancellationToken) =>
        RunAloneAsync<ReadOutcome>(
            isUser: true,
            token => ReadCoreAsync(settings, range, token),
            () =>
            {
                // Cancelling a read closes the connection, also when the device is busy with the request of someone else.
                Close(ConnectionFailure.Cancelled);
                return new ReadOutcome.Failed(ConnectionFailure.Cancelled);
            },
            cancellationToken);

    /// <summary>Reads for the user over the open connection, and never opens one.</summary>
    /// <returns>Null when no connection is open, or when something else closed it during the read.</returns>
    public Task<ReadOutcome?> ReadIfOpenAsync(ReadRange range, CancellationToken cancellationToken) =>
        RunAloneAsync(
            isUser: true,
            token => ReadIfOpenCoreAsync(range, token),
            () => new ReadOutcome.Failed(ConnectionFailure.Cancelled),
            cancellationToken);

    /// <summary>The same for the observation, which gives its turn to the user and wants to know how long the device takes.</summary>
    public Task<TimedOutcome?> ObserveAsync(ReadRange range, CancellationToken cancellationToken) =>
        RunAloneAsync(
            isUser: false,
            async token =>
            {
                var sent = time.GetTimestamp();
                var outcome = await ReadIfOpenCoreAsync(range, token).ConfigureAwait(false);
                return outcome is null ? null : new TimedOutcome(outcome, time.GetElapsedTime(sent));
            },
            () => new TimedOutcome(new ReadOutcome.Failed(ConnectionFailure.Cancelled), TimeSpan.Zero),
            cancellationToken);

    /// <summary>Opens a new connection, reads one register to prove that the device answers, and closes it.</summary>
    public Task<TestOutcome> TestAsync(TcpSettings settings, CancellationToken cancellationToken) =>
        RunAloneAsync<TestOutcome>(
            isUser: true,
            token => TestCoreAsync(settings, token),
            () => new TestOutcome.Failed(ConnectionFailure.Cancelled),
            cancellationToken);

    public void Disconnect()
    {
        if (_turns.IsTaken)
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

        using (turn)
        {
            return await operation(either.Token).ConfigureAwait(false);
        }
    }

    private async Task<ReadOutcome> ReadCoreAsync(TcpSettings settings, ReadRange range, CancellationToken cancellationToken)
    {
        if (_settings?.Endpoint != settings.Endpoint)
        {
            Close(null);
        }
        else if (_connection is { HasUnexpectedData: true })
        {
            Close(ConnectionFailure.MalformedResponse);
        }

        if (_connection is null && await OpenAsync(settings, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return new ReadOutcome.Failed(refused);
        }

        // Dispose may have closed it meanwhile.
        if (_connection is not { } connection)
        {
            return new ReadOutcome.Failed(ConnectionFailure.Cancelled);
        }

        var outcome = await connection.ReadAsync(settings.Unit, range, settings.Timeout, cancellationToken).ConfigureAwait(false);
        if (outcome is ReadOutcome.Failed(var failure))
        {
            // A late response would otherwise become the answer to the next request.
            Close(failure);
        }
        else
        {
            CountAnswer();
        }

        return outcome;
    }

    private async Task<ReadOutcome?> ReadIfOpenCoreAsync(ReadRange range, CancellationToken cancellationToken)
    {
        IModbusConnection? connection;
        TcpSettings? settings;
        lock (_gate)
        {
            (connection, settings) = (_connection, _settings);
        }

        if (connection is null || settings is null)
        {
            return null;
        }

        var outcome = connection.HasUnexpectedData
            ? new ReadOutcome.Failed(ConnectionFailure.MalformedResponse)
            : await connection.ReadAsync(settings.Unit, range, settings.Timeout, cancellationToken).ConfigureAwait(false);
        if (outcome is not ReadOutcome.Failed(var failure))
        {
            CountAnswer();
            return outcome;
        }

        // The read also fails when the user closes the connection under it, and then it is not the cause.
        return Close(failure) ? outcome : null;
    }

    /// <returns>Why the connection did not open, or null when it is open and kept.</returns>
    private async Task<ConnectionFailure?> OpenAsync(TcpSettings settings, CancellationToken cancellationToken) =>
        await connector.ConnectAsync(settings.Endpoint, settings.Timeout, cancellationToken).ConfigureAwait(false) switch
        {
            ConnectOutcome.Opened(var opened) => TryKeep(opened, settings) ? null : ConnectionFailure.Cancelled,
            ConnectOutcome.Failed(var failure) => failure,
            _ => throw new UnreachableException(),
        };

    private async Task<TestOutcome> TestCoreAsync(TcpSettings settings, CancellationToken cancellationToken)
    {
        Close(null);
        try
        {
            return await ReadCoreAsync(settings, _testRange, cancellationToken).ConfigureAwait(false) switch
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

    private bool TryKeep(IModbusConnection connection, TcpSettings settings)
    {
        lock (_gate)
        {
            if (_closing.IsCancellationRequested)
            {
                connection.Dispose();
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
            if (!_hasAnswered)
            {
                (Answered, _hasAnswered) = (Answered + 1, true);
            }
        }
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
                Drop = cause is null ? null : Drop;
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
