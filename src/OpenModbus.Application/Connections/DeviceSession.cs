using System.Diagnostics;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Connections;

/// <summary>
/// Owns the connection to one device, keeps it open between reads and runs one operation at a time.
/// Starting a second one is a programming error, because the interface disables its commands meanwhile.
/// </summary>
public sealed class DeviceSession(IModbusConnector connector) : IDisposable
{
    private readonly CancellationTokenSource _closing = new();

    // Dispose may run while an operation is opening a connection.
    private readonly Lock _gate = new();
    private IModbusConnection? _connection;
    private TcpEndpoint? _endpoint;
    private int _isBusy;

    public bool IsConnected => _connection is not null;

    public Task<ReadOutcome> ReadAsync(TcpSettings settings, ReadRange range, CancellationToken cancellationToken) =>
        RunAloneAsync(token => ReadCoreAsync(settings, range, token), cancellationToken);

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

        var connection = _connection;
        if (connection is null)
        {
            switch (await connector.ConnectAsync(settings.Endpoint, settings.Timeout, cancellationToken).ConfigureAwait(false))
            {
                case ConnectOutcome.Opened(var opened) when TryKeep(opened, settings.Endpoint):
                    connection = opened;
                    break;
                case ConnectOutcome.Opened:
                    return new ReadOutcome.Failed(ConnectionFailure.Cancelled);
                case ConnectOutcome.Failed(var failure):
                    return new ReadOutcome.Failed(failure);
                default:
                    throw new UnreachableException();
            }
        }

        var outcome = await connection.ReadAsync(settings.Unit, range, settings.Timeout, cancellationToken).ConfigureAwait(false);
        if (outcome is ReadOutcome.Failed)
        {
            // A late response would otherwise become the answer to the next request.
            Close();
        }

        return outcome;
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
