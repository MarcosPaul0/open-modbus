using System.Net.Sockets;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Modbus;

internal sealed class TcpTransportFactory : ITransportFactory
{
    // A longer name cannot exist, and the system reports it with an error that does not say so.
    private const int LongestHost = 255;

    /// <summary>Opens the socket. A test replaces it to cause what a local network cannot.</summary>
    internal Func<TcpClient, TcpEndpoint, CancellationToken, Task> OpenSocketAsync { get; init; } =
        (client, endpoint, token) => client.ConnectAsync(endpoint.Host.Value, endpoint.Port.Value, token).AsTask();

    public Type SettingsType => typeof(TcpSettings);

    public async Task<IChannel> OpenChannelAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        var endpoint = ((TcpSettings)settings).Endpoint;
        if (endpoint.Host.Value.Length > LongestHost)
        {
            throw new SocketException((int)SocketError.HostNotFound);
        }

        var client = new TcpClient();
        try
        {
            // Some systems do not cancel the search for a name, so the wait ends by itself.
            await OpenSocketAsync(client, endpoint, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
            return new TcpChannel(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public IFrameExchange CreateExchange(IChannel channel, ConnectionSettings settings) => new TcpExchange(channel.Stream);

    // A network stream wraps the socket error in an IOException.
    public ConnectionFailure? FailureOf(Exception error, bool isOpening) =>
        (error as SocketException ?? error.InnerException as SocketException)?.SocketErrorCode switch
        {
            null => !isOpening && error is IOException or InvalidOperationException ? ConnectionFailure.ClosedByServer : null,
            SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain => ConnectionFailure.HostNotFound,
            SocketError.ConnectionRefused => ConnectionFailure.Refused,
            SocketError.NetworkUnreachable or SocketError.HostUnreachable => ConnectionFailure.NetworkUnreachable,
            SocketError.TimedOut => isOpening ? ConnectionFailure.ConnectTimeout : ConnectionFailure.ResponseTimeout,
            SocketError.ConnectionReset or SocketError.ConnectionAborted or SocketError.Shutdown => ConnectionFailure.ClosedByServer,
            _ => ConnectionFailure.Other,
        };
}
