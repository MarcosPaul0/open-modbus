using System.Net.Sockets;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Modbus;

internal sealed class FluentModbusConnector(TimeProvider timeProvider) : IModbusConnector
{
    // A longer name cannot exist, and the system reports it with an error that does not say so.
    private const int LongestHost = 255;

    /// <summary>Opens the socket. A test replaces it to cause what a local network cannot.</summary>
    internal Func<TcpClient, TcpEndpoint, CancellationToken, Task> OpenSocketAsync { get; init; } =
        (client, endpoint, token) => client.ConnectAsync(endpoint.Host.Value, endpoint.Port.Value, token).AsTask();

    public async Task<ConnectOutcome> ConnectAsync(TcpEndpoint endpoint, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        if (endpoint.Host.Value.Length > LongestHost)
        {
            return new ConnectOutcome.Failed(ConnectionFailure.HostNotFound);
        }

        using var deadline = new Deadline(timeout, timeProvider, cancellationToken);

        // FluentModbus connects only to an IP address and without a token, so it receives an open client.
        var client = new TcpClient();
        try
        {
            // Some systems do not cancel the search for a name, so the wait ends by itself.
            await OpenSocketAsync(client, endpoint, deadline.Token).WaitAsync(deadline.Token).ConfigureAwait(false);
            return new ConnectOutcome.Opened(new FluentModbusConnection(client, timeProvider));
        }
        catch (Exception error) when (error is SocketException or OperationCanceledException)
        {
            client.Dispose();
            return new ConnectOutcome.Failed(FailureMapper.FromConnect(error, deadline));
        }
    }
}
