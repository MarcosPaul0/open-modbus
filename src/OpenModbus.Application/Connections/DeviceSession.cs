using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Application.Connections;

/// <summary>Owns the connection to one device.</summary>
public sealed class DeviceSession(IModbusConnector connector)
{
    public async Task<ReadOutcome> ReadAsync(TcpSettings settings, ReadRange range, CancellationToken cancellationToken)
    {
        switch (await connector.ConnectAsync(settings.Endpoint, settings.Timeout, cancellationToken))
        {
            case ConnectOutcome.Opened(var connection):
                using (connection)
                {
                    return await connection.ReadAsync(settings.Unit, range, settings.Timeout, cancellationToken);
                }

            case ConnectOutcome.Failed(var failure):
                return new ReadOutcome.Failed(failure);

            default:
                throw new System.Diagnostics.UnreachableException();
        }
    }
}
