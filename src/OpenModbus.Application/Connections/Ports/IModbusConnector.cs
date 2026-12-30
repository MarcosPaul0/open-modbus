using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Connections;

public interface IModbusConnector
{
    Task<ConnectOutcome> ConnectAsync(TcpEndpoint endpoint, ResponseTimeout timeout, CancellationToken cancellationToken);
}
