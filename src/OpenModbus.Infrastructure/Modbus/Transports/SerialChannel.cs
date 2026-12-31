using System.IO.Ports;

namespace OpenModbus.Infrastructure.Modbus;

internal sealed class SerialChannel(SerialPort port) : ISerialChannel
{
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _isClosing;

    public Stream Stream { get; } = new PolledStream(port.BaseStream, () => port.BytesToRead);

    /// <summary>Never, because whatever is left on the line is discarded before each request.</summary>
    public bool HasUnexpectedData => false;

    /// <summary>Ends when the port is free again.</summary>
    public Task Closed => _closed.Task;

    public bool DiscardInput()
    {
        if (port.BytesToRead <= 0)
        {
            return false;
        }

        port.DiscardInBuffer();
        return true;
    }

    /// <summary>Closes in the background, because a converter that was removed may hold whoever closes its port.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isClosing, 1) == 0)
        {
            _ = Task.Run(Close);
        }
    }

    private void Close()
    {
        try
        {
            port.Dispose();
        }
        catch (Exception error) when (error is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            // The port is gone, and there is nothing left to close.
        }
        finally
        {
            _closed.SetResult();
        }
    }
}
