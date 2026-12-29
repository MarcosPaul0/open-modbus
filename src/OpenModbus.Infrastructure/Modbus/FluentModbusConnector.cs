using System.Net.Sockets;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Modbus;

internal sealed class FluentModbusConnector : IModbusConnector
{
    public async Task<ConnectOutcome> ConnectAsync(TcpEndpoint endpoint, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        // FluentModbus connects only to an IP address and without a token, so it receives an open client.
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(endpoint.Host.Value, endpoint.Port.Value, cancellationToken).ConfigureAwait(false);
            return new ConnectOutcome.Opened(new FluentModbusConnection(client));
        }
        catch (SocketException)
        {
            client.Dispose();
            return new ConnectOutcome.Failed(ConnectionFailure.Other);
        }
    }
}
