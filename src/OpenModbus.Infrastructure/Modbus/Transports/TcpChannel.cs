using System.Net.Sockets;

namespace OpenModbus.Infrastructure.Modbus;

internal sealed class TcpChannel(TcpClient tcp) : IChannel
{
    public Stream Stream { get; } = tcp.GetStream();

    public bool HasUnexpectedData
    {
        get
        {
            try
            {
                return tcp.Available > 0;
            }
            catch (Exception error) when (error is SocketException or ObjectDisposedException)
            {
                // The connection broke while idle, or is being closed now, so it must not be used either.
                return true;
            }
        }
    }

    public void Dispose() => tcp.Dispose();
}
