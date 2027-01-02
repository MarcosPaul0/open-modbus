using System.Buffers.Binary;

namespace OpenModbus.Simulator;

/// <summary>
/// A Modbus RTU device at the end of a serial line. It is written without the code of the product,
/// so that the product is not tested against itself.
/// </summary>
public sealed class SimulatedSerialDevice : SimulatedDevice
{
    // The Unit ID, the function code, the address, the quantity and the CRC.
    private const int RequestLength = 8;

    private readonly Stream _line;
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _writing = new(1);

    private SimulatedSerialDevice(Stream line)
    {
        _line = line;
        Ended = ServeAsync();
    }

    /// <summary>Ends when the line does.</summary>
    public Task Ended { get; }

    /// <param name="line">It is closed together with the device.</param>
    public static SimulatedSerialDevice Start(Stream line) => new(line);

    /// <summary>Puts bytes on the line that no request asked for.</summary>
    public async Task SendAsync(params byte[] bytes)
    {
        await _writing.WaitAsync(_stop.Token);
        try
        {
            await _line.WriteAsync(bytes, _stop.Token);
        }
        finally
        {
            _writing.Release();
        }
    }

    /// <summary>Adds the Unit ID and the CRC.</summary>
    public static byte[] Frame(byte unit, params byte[] answer)
    {
        byte[] frame = [unit, .. answer, 0, 0];
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(frame.Length - 2), Check(frame.AsSpan(0, frame.Length - 2)));
        return frame;
    }

    public override void Dispose()
    {
        _stop.Cancel();
        _line.Dispose();
    }

    private async Task ServeAsync()
    {
        var frame = new byte[RequestLength];
        var length = 0;
        try
        {
            while (true)
            {
                await _line.ReadExactlyAsync(frame.AsMemory(length), _stop.Token);
                if (Check(frame.AsSpan(0, RequestLength - 2)) != BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(RequestLength - 2)))
                {
                    // It is not the start of a request, so another one is looked for from the next byte on.
                    frame.AsSpan(1).CopyTo(frame);
                    length = RequestLength - 1;
                    continue;
                }

                length = 0;
                var request = new SimulatedRequest(1, frame[0], frame[1], BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(2)), BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(4)));
                Record(request);

                // A device that is late still receives the next request.
                _ = ReplyAsync(request);
            }
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or ObjectDisposedException or InvalidOperationException)
        {
            // The line or the device was stopped.
        }
    }

    private async Task ReplyAsync(SimulatedRequest request)
    {
        try
        {
            var reply = await Behavior(request);
            if (reply is SimulatedReply.Noise(var noise))
            {
                await SendAsync(noise);
                return;
            }

            var frame = Frame((byte)(request.Unit + (reply is SimulatedReply.WrongHeader(_, var offset) ? offset : 0)), AnswerOf(request, reply));
            if (reply is SimulatedReply.Damaged)
            {
                frame[^3] ^= 0x01;
            }

            await SendAsync(frame);
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Nobody listens any more.
        }
    }

    // CRC-16 of Modbus, one bit at a time over a register of 32 bits.
    private static ushort Check(ReadOnlySpan<byte> bytes)
    {
        uint register = 0xFFFF;
        foreach (var one in bytes)
        {
            register ^= one;
            for (var i = 0; i < 8; i++)
            {
                var carry = (register & 1) != 0;
                register >>= 1;
                register = carry ? register ^ 0xA001 : register;
            }
        }

        return (ushort)register;
    }
}
