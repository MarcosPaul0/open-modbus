using System.Diagnostics;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Connections;

/// <summary>Owns the connection to one device and keeps it open between reads.</summary>
public sealed class DeviceSession(IModbusConnector connector) : IDisposable
{
    private IModbusConnection? _connection;
    private TcpEndpoint? _endpoint;

    public bool IsConnected => _connection is not null;

    public async Task<ReadOutcome> ReadAsync(TcpSettings settings, ReadRange range, CancellationToken cancellationToken)
    {
        if (_endpoint != settings.Endpoint || _connection is { HasUnexpectedData: true })
        {
            Disconnect();
        }

        if (_connection is null && await OpenAsync(settings, cancellationToken) is { } failure)
        {
            return new ReadOutcome.Failed(failure);
        }

        var outcome = await _connection!.ReadAsync(settings.Unit, range, settings.Timeout, cancellationToken);
        if (outcome is ReadOutcome.Failed)
        {
            // A late response would otherwise become the answer to the next request.
            Disconnect();
        }

        return outcome;
    }

    public void Disconnect()
    {
        _connection?.Dispose();
        (_connection, _endpoint) = (null, null);
    }

    public void Dispose() => Disconnect();

    private async Task<ConnectionFailure?> OpenAsync(TcpSettings settings, CancellationToken cancellationToken)
    {
        switch (await connector.ConnectAsync(settings.Endpoint, settings.Timeout, cancellationToken))
        {
            case ConnectOutcome.Opened(var connection):
                (_connection, _endpoint) = (connection, settings.Endpoint);
                return null;
            case ConnectOutcome.Failed(var failure):
                return failure;
            default:
                throw new UnreachableException();
        }
    }
}
