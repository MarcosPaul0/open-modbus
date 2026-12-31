using System.Runtime.InteropServices;
using System.Text;

namespace OpenModbus.Simulator;

/// <summary>
/// A virtual serial port of Linux. This stream is one end, and a program opens the other one by its
/// path, as any serial port. Closing the stream makes the port disappear.
/// </summary>
public sealed class PseudoTerminal : Stream
{
    // For reading and writing, without controlling this process and without passing to the ones that it starts.
    private const int OpenFlags = 0x80102;
    private const int LongestPath = 64;
    private const short HasInput = 1;
    private const int PollMilliseconds = 5;

    private readonly int _descriptor;
    private readonly Lock _gate = new();
    private bool _isClosed;

    public PseudoTerminal()
    {
        _descriptor = posix_openpt(OpenFlags);
        var path = new byte[LongestPath];
        if (_descriptor < 0 || grantpt(_descriptor) != 0 || unlockpt(_descriptor) != 0 || ptsname_r(_descriptor, path, path.Length) != 0)
        {
            throw new IOException("The system did not give a virtual port.");
        }

        // The system soon gives the path of a port that disappeared to another one, and who looks for the first would take it.
        PortName = Path.Combine(Path.GetTempPath(), $"tty-{Guid.NewGuid():N}");
        File.CreateSymbolicLink(PortName, Encoding.ASCII.GetString(path).TrimEnd('\0'));
    }

    /// <summary>The path of the port that a program opens.</summary>
    public string PortName { get; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    // It looks from time to time, because a pending read of the system could not be ended.
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            if (TryRead(buffer.Span) is > 0 and var count)
            {
                return count;
            }

            await Task.Delay(PollMilliseconds, cancellationToken);
        }
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            if (write(_descriptor, buffer.AsSpan(offset, count).ToArray(), count) != count)
            {
                throw new IOException("The virtual port did not take the bytes.");
            }
        }
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        lock (_gate)
        {
            if (!_isClosed)
            {
                _isClosed = true;
                File.Delete(PortName);
                _ = close(_descriptor);
            }
        }

        base.Dispose(disposing);
    }

    /// <returns>How many bytes there were, or 0 while no program has the port open.</returns>
    private int TryRead(Span<byte> buffer)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isClosed, this);
            var state = new PollState { Descriptor = _descriptor, Events = HasInput };
            if (poll(ref state, 1, 0) <= 0 || (state.Returned & HasInput) == 0)
            {
                return 0;
            }

            var bytes = new byte[buffer.Length];
            var count = (int)read(_descriptor, bytes, bytes.Length);
            bytes.AsSpan(0, Math.Max(count, 0)).CopyTo(buffer);
            return count;
        }
    }

    [DllImport("libc")]
    private static extern int posix_openpt(int flags);

    [DllImport("libc")]
    private static extern int grantpt(int descriptor);

    [DllImport("libc")]
    private static extern int unlockpt(int descriptor);

    [DllImport("libc")]
    private static extern int ptsname_r(int descriptor, byte[] path, nint length);

    [DllImport("libc")]
    private static extern int poll(ref PollState state, nuint count, int milliseconds);

    [DllImport("libc")]
    private static extern nint read(int descriptor, byte[] buffer, nint count);

    [DllImport("libc")]
    private static extern nint write(int descriptor, byte[] buffer, nint count);

    [DllImport("libc")]
    private static extern int close(int descriptor);

    [StructLayout(LayoutKind.Sequential)]
    private struct PollState
    {
        public int Descriptor;
        public short Events;
        public short Returned;
    }
}
