using System.Diagnostics;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Connections;

/// <summary>
/// Owns the connection to one device, keeps it open between reads and runs one operation at a time.
/// Starting a second one is a programming error, because the interface disables its commands meanwhile.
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
    private TcpEndpoint? _endpoint;
    private int _isBusy;

    public bool IsConnected => _connection is not null;

    /// <summary>Closes any open connection and opens a new one. It sends no request.</summary>
    /// <returns>Why the connection did not open, or null when it did.</returns>
    public Task<ConnectionFailure?> ConnectAsync(TcpSettings settings, CancellationToken cancellationToken) =>
        RunAloneAsync(
            token =>
            {
                Close();
                return OpenAsync(settings, token);
            },
            cancellationToken);

    public Task<ReadOutcome> ReadAsync(TcpSettings settings, ReadRange range, CancellationToken cancellationToken) =>
        RunAloneAsync(token => ReadCoreAsync(settings, range, token), cancellationToken);

    /// <summary>Opens a new connection, reads one register to prove that the device answers, and closes it.</summary>
    public Task<TestOutcome> TestAsync(TcpSettings settings, CancellationToken cancellationToken) =>
        RunAloneAsync(token => TestCoreAsync(settings, token), cancellationToken);

    public void Disconnect()
    {
        if (Volatile.Read(ref _isBusy) == 1)
        {
            throw new InvalidOperationException("An operation is running. Cancel it instead.");
        }

        Close();
    }

    /// <summary>Safe at any moment. It does not wait for the running operation.</summary>
    public void Dispose()
    {
        _closing.Cancel();
        Close();
    }

    private async Task<T> RunAloneAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _isBusy, 1) == 1)
        {
            throw new InvalidOperationException("Another operation is running.");
        }

        try
        {
            using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _closing.Token);
            return await operation(either.Token).ConfigureAwait(false);
        }
        finally
        {
            Volatile.Write(ref _isBusy, 0);
        }
    }

    private async Task<ReadOutcome> ReadCoreAsync(TcpSettings settings, ReadRange range, CancellationToken cancellationToken)
    {
        if (_endpoint != settings.Endpoint || _connection is { HasUnexpectedData: true })
        {
            Close();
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
        if (outcome is ReadOutcome.Failed)
        {
            // A late response would otherwise become the answer to the next request.
            Close();
        }

        return outcome;
    }

    /// <returns>Why the connection did not open, or null when it is open and kept.</returns>
    private async Task<ConnectionFailure?> OpenAsync(TcpSettings settings, CancellationToken cancellationToken) =>
        await connector.ConnectAsync(settings.Endpoint, settings.Timeout, cancellationToken).ConfigureAwait(false) switch
        {
            ConnectOutcome.Opened(var opened) => TryKeep(opened, settings.Endpoint) ? null : ConnectionFailure.Cancelled,
            ConnectOutcome.Failed(var failure) => failure,
            _ => throw new UnreachableException(),
        };

    private async Task<TestOutcome> TestCoreAsync(TcpSettings settings, CancellationToken cancellationToken)
    {
        Close();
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
            Close();
        }
    }

    private bool TryKeep(IModbusConnection connection, TcpEndpoint endpoint)
    {
        lock (_gate)
        {
            if (!_closing.IsCancellationRequested)
            {
                (_connection, _endpoint) = (connection, endpoint);
                return true;
            }
        }

        connection.Dispose();
        return false;
    }

    private void Close()
    {
        lock (_gate)
        {
            _connection?.Dispose();
            (_connection, _endpoint) = (null, null);
        }
    }
}
