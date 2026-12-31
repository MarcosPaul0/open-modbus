using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Connections;

public interface IModbusConnector
{
    Task<ConnectOutcome> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken);
}
