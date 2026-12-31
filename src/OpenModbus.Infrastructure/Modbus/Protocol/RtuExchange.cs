using System.Buffers.Binary;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>
/// Frames of a serial line: the Unit ID, the function code with its data, and a CRC. Nothing in them
/// says which request an answer belongs to, so the line must be silent before each one.
/// </summary>
internal sealed class RtuExchange(ISerialChannel channel, SerialLine line, QuietLine quiet, TimeProvider timeProvider) : IFrameExchange
{
    // The Unit ID, the function code and the count of bytes, or the code of an exception.
    private const int StartLength = 3;
    private const int UnitLength = 1;

    // The function code, the address and the quantity.
    private const int RequestLength = 5;

    private long _lastByte = timeProvider.GetTimestamp();
    private (UnitId Unit, ReadRange Range, ResponseTimeout Timeout)? _next;

    public async Task SettleAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken)
    {
        _next = (unit, range, timeout);
        await WaitAsync(quiet.LeftBefore(unit, range), cancellationToken).ConfigureAwait(false);
        var start = timeProvider.GetTimestamp();
        while (true)
        {
            if (channel.DiscardInput())
            {
                _lastByte = timeProvider.GetTimestamp();
            }

            var left = line.Silence - timeProvider.GetElapsedTime(_lastByte);
            if (left <= TimeSpan.Zero)
            {
                return;
            }

            if (timeProvider.GetElapsedTime(start) >= TimeSpan.FromMilliseconds(timeout.Value))
            {
                throw new MalformedResponseException();
            }

            await WaitAsync(left, cancellationToken).ConfigureAwait(false);
        }
    }

    public TimeSpan TimeOnLine(ReadRange range) =>
        line.TimeOf(UnitLength + RequestLength + Crc16.Length + StartLength + DataLength(range.Area.IsBits(), range.Quantity) + Crc16.Length);

    public async Task<byte[]> ExchangeAsync(byte unit, ReadOnlyMemory<byte> request, CancellationToken cancellationToken)
    {
        var isAnswered = false;
        if (_next is { } next)
        {
            quiet.Send(next.Unit, next.Range);
        }

        try
        {
            await channel.Stream.WriteAsync(CreateFrame(unit, request.Span), cancellationToken).ConfigureAwait(false);
            var answer = await ReceiveAsync(unit, request, cancellationToken).ConfigureAwait(false);
            isAnswered = true;
            return answer;
        }
        catch (DeviceRefusedException)
        {
            isAnswered = true;
            throw;
        }
        finally
        {
            _lastByte = timeProvider.GetTimestamp();
            Remember(isAnswered);
        }
    }

    // A delay drops the fraction of a millisecond, and what is left of it would keep a loop busy.
    private Task WaitAsync(TimeSpan time, CancellationToken cancellationToken) =>
        Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(time.TotalMilliseconds)), timeProvider, cancellationToken);

    private void Remember(bool isAnswered)
    {
        if (_next is not { } request)
        {
            return;
        }

        if (isAnswered)
        {
            quiet.Answer();
        }
        else
        {
            quiet.GiveUp(request.Unit, request.Range, request.Timeout);
        }
    }

    private async Task<byte[]> ReceiveAsync(byte unit, ReadOnlyMemory<byte> request, CancellationToken cancellationToken)
    {
        var start = new byte[StartLength];
        await channel.Stream.ReadExactlyAsync(start, cancellationToken).ConfigureAwait(false);
        var function = request.Span[0];
        var expected = DataLength(function is 1 or 2, BinaryPrimitives.ReadUInt16BigEndian(request.Span[3..]));
        var isException = start[1] == (function | AnswerRules.ExceptionFlag);
        if (start[0] != unit || !isException && (start[1] != function || start[2] != expected))
        {
            throw new MalformedResponseException();
        }

        var frame = new byte[StartLength + (isException ? 0 : expected) + Crc16.Length];
        start.CopyTo(frame, 0);
        await channel.Stream.ReadExactlyAsync(frame.AsMemory(StartLength), cancellationToken).ConfigureAwait(false);
        if (Crc16.Of(frame.AsSpan(..^Crc16.Length)) != BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(^Crc16.Length..)))
        {
            throw new MalformedResponseException();
        }

        var answer = frame[UnitLength..^Crc16.Length];
        AnswerRules.Check(answer, function);
        return answer;
    }

    private static byte[] CreateFrame(byte unit, ReadOnlySpan<byte> request)
    {
        var frame = new byte[UnitLength + request.Length + Crc16.Length];
        frame[0] = unit;
        request.CopyTo(frame.AsSpan(UnitLength));
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(^Crc16.Length..), Crc16.Of(frame.AsSpan(..^Crc16.Length)));
        return frame;
    }

    private static int DataLength(bool isBits, int quantity) => isBits ? (quantity + 7) / 8 : quantity * 2;
}
