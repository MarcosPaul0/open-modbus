using System.Buffers.Binary;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>
/// Accepts only the answer of the pending request, by its transaction ID and Unit ID. FluentModbus ignores
/// both, so a late answer would become the result of another read.
/// </summary>
internal sealed class TcpExchange(Stream stream) : IFrameExchange
{
    private const int HeaderLength = 7;

    // What the length field of the header may say: the Unit ID, the function code and 1 to 252 bytes.
    private const int MinLength = 3;
    private const int MaxLength = 254;

    private ushort _transaction;

    /// <summary>The network has no turns.</summary>
    public Task SettleAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken) => Task.CompletedTask;

    public TimeSpan TimeOnLine(ReadRange range) => TimeSpan.Zero;

    public async Task<byte[]> ExchangeAsync(byte unit, ReadOnlyMemory<byte> request, CancellationToken cancellationToken)
    {
        _transaction++;
        await stream.WriteAsync(CreateFrame(unit, request.Span), cancellationToken).ConfigureAwait(false);

        var header = new byte[HeaderLength];
        await stream.ReadExactlyAsync(header, cancellationToken).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
        if (BinaryPrimitives.ReadUInt16BigEndian(header) != _transaction
            || BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2)) != 0
            || header[6] != unit
            || length is < MinLength or > MaxLength)
        {
            throw new MalformedResponseException();
        }

        var answer = new byte[length - 1];
        await stream.ReadExactlyAsync(answer, cancellationToken).ConfigureAwait(false);
        AnswerRules.Check(answer, request.Span[0]);
        return answer;
    }

    private byte[] CreateFrame(byte unit, ReadOnlySpan<byte> request)
    {
        var frame = new byte[HeaderLength + request.Length];
        BinaryPrimitives.WriteUInt16BigEndian(frame, _transaction);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(4), (ushort)(request.Length + 1));
        frame[6] = unit;
        request.CopyTo(frame.AsSpan(HeaderLength));
        return frame;
    }
}
