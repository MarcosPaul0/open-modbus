namespace OpenModbus.Infrastructure.Modbus;

/// <summary>
/// Reads a serial port only when something arrived. On Windows the library ignores the token of a read,
/// which would last until the next byte, or for ever, and then take the bytes of the next answer.
/// </summary>
internal sealed class PolledStream(Stream port, Func<int> countArrived) : Stream
{
    // The clock of the port, and not of the application: it only says how often to look.
    private static readonly TimeSpan _pause = TimeSpan.FromMilliseconds(2);

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        int arrived;
        while ((arrived = countArrived()) <= 0)
        {
            await Task.Delay(_pause, cancellationToken).ConfigureAwait(false);
        }

        return await port.ReadAsync(buffer[..Math.Min(arrived, buffer.Length)], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A write that is left behind can only send its own request, which the quiet period already covers.</summary>
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
        await port.WriteAsync(buffer, cancellationToken).AsTask().WaitAsync(cancellationToken).ConfigureAwait(false);

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Flush() => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
