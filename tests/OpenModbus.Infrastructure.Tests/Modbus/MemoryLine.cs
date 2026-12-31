using System.IO.Pipelines;
using OpenModbus.Infrastructure.Modbus;

namespace OpenModbus.Infrastructure.Tests.Modbus;

/// <summary>A serial line in memory. The product has one end and <see cref="Device"/> is the other.</summary>
internal sealed class MemoryLine : ISerialChannel
{
    private readonly Pipe _toDevice = new();
    private readonly Pipe _toProduct = new();

    public MemoryLine()
    {
        Stream = new End(_toProduct.Reader, _toDevice.Writer);
        Device = new End(_toDevice.Reader, _toProduct.Writer);
    }

    public Stream Stream { get; }

    public Stream Device { get; }

    public bool HasUnexpectedData => false;

    /// <summary>Whether something arrives each time that the product looks, as on a line that is never silent.</summary>
    public bool IsNoisy { get; set; }

    public bool DiscardInput()
    {
        if (!_toProduct.Reader.TryRead(out var arrived))
        {
            return IsNoisy;
        }

        _toProduct.Reader.AdvanceTo(arrived.Buffer.End);
        return IsNoisy || !arrived.Buffer.IsEmpty;
    }

    public void Dispose()
    {
        Stream.Dispose();
        Device.Dispose();
    }

    private sealed class End(PipeReader input, PipeWriter output) : Stream
    {
        private readonly Stream _input = input.AsStream();
        private readonly Stream _output = output.AsStream();

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => _input.ReadAsync(buffer, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => _output.WriteAsync(buffer, cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            _input.Dispose();
            _output.Dispose();
            base.Dispose(disposing);
        }
    }
}
