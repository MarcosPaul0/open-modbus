using System.Buffers.Binary;
using System.Net.Sockets;
using FluentModbus;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>
/// Exchanges each request over the stream and accepts only its own answer. FluentModbus ignores the
/// transaction ID and the Unit ID of an answer, so a late one would become the result of another read.
/// </summary>
internal sealed class CheckedModbusClient(NetworkStream stream) : ModbusTcpClient
{
    private const int HeaderLength = 7;
    private const byte ExceptionFlag = 0x80;

    // What the length field of the header may say: the Unit ID, the function code and 1 to 252 bytes.
    private const int MinLength = 3;
    private const int MaxLength = 254;

    private ushort _transaction;

    protected override async Task<Memory<byte>> TransceiveFrameAsync(
        byte unitIdentifier,
        ModbusFunctionCode functionCode,
        Action<ExtendedBinaryWriter> extendFrame,
        CancellationToken cancellationToken = default)
    {
        _transaction++;
        await stream.WriteAsync(CreateRequest(unitIdentifier, extendFrame), cancellationToken).ConfigureAwait(false);

        var header = new byte[HeaderLength];
        await stream.ReadExactlyAsync(header, cancellationToken).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
        if (BinaryPrimitives.ReadUInt16BigEndian(header) != _transaction
            || BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2)) != 0
            || header[6] != unitIdentifier
            || length is < MinLength or > MaxLength)
        {
            throw new MalformedResponseException();
        }

        var answer = new byte[length - 1];
        await stream.ReadExactlyAsync(answer, cancellationToken).ConfigureAwait(false);
        if (answer[0] == ((byte)functionCode | ExceptionFlag) && answer.Length == 2)
        {
            throw new DeviceRefusedException(answer[1]);
        }

        // The second byte counts the ones after it.
        return answer[0] == (byte)functionCode && answer[1] == answer.Length - 2
            ? answer
            : throw new MalformedResponseException();
    }

    private byte[] CreateRequest(byte unitIdentifier, Action<ExtendedBinaryWriter> extendFrame)
    {
        using var frame = new MemoryStream();
        using var writer = new ExtendedBinaryWriter(frame);
        frame.Position = HeaderLength;
        extendFrame(writer);
        writer.Flush();

        var request = frame.ToArray();
        BinaryPrimitives.WriteUInt16BigEndian(request, _transaction);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(4), (ushort)(request.Length - HeaderLength + 1));
        request[6] = unitIdentifier;
        return request;
    }
}
