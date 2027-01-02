using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace OpenModbus.Simulator;

/// <summary>The memory and the answers of a simulated device, whatever the way to reach it.</summary>
public abstract class SimulatedDevice : IDisposable
{
    private const byte IllegalFunction = 1;
    private const byte IllegalAddress = 2;
    private const byte IllegalValue = 3;

    private readonly ConcurrentQueue<SimulatedRequest> _requests = new();
    private readonly ConcurrentDictionary<(byte Function, int Address), ushort> _replaced = new();
    private readonly SemaphoreSlim _arrived = new(0);

    public IReadOnlyList<SimulatedRequest> Requests => [.. _requests];

    /// <summary>Replaces the normal answers. It may wait, to keep a request pending.</summary>
    public Func<SimulatedRequest, Task<SimulatedReply>> Behavior { get; set; } =
        _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());

    /// <summary>Serves other values from an address on, in place of the ones of <see cref="SimulatedMemory"/>.</summary>
    public void Set(byte function, int address, params ReadOnlySpan<ushort> values)
    {
        for (var i = 0; i < values.Length; i++)
        {
            _replaced[(function, address + i)] = values[i];
        }
    }

    private ushort? Read(byte function, int address) => _replaced.TryGetValue((function, address), out var value) ? value : SimulatedMemory.Read(function, address);

    /// <summary>Waits until that many requests arrived since the start.</summary>
    public async Task WaitForRequestsAsync(int count, CancellationToken cancellationToken)
    {
        while (_requests.Count < count)
        {
            await _arrived.WaitAsync(cancellationToken);
        }
    }

    /// <summary>Never answers.</summary>
    public void StaySilent() => Behavior = _ => new TaskCompletionSource<SimulatedReply>().Task;

    public abstract void Dispose();

    private protected void Record(SimulatedRequest request)
    {
        _requests.Enqueue(request);
        _arrived.Release();
    }

    /// <summary>The function code and its data, for any reply that has them.</summary>
    private protected byte[] AnswerOf(SimulatedRequest request, SimulatedReply reply) => reply switch
    {
        SimulatedReply.DeviceException(var code) => ExceptionAnswer(request, code),
        SimulatedReply.Raw(var raw) => raw,
        _ => Answer(request),
    };

    /// <summary>The function code and its data, or an exception.</summary>
    private byte[] Answer(SimulatedRequest request)
    {
        var isBits = request.Function is 1 or 2;
        if (request.Function is < 1 or > 4)
        {
            return ExceptionAnswer(request, IllegalFunction);
        }

        if (request.Quantity < 1 || request.Quantity > (isBits ? 2_000 : 125))
        {
            return ExceptionAnswer(request, IllegalValue);
        }

        var data = new byte[isBits ? (request.Quantity + 7) / 8 : request.Quantity * 2];
        for (var i = 0; i < request.Quantity; i++)
        {
            if (Read(request.Function, request.Address + i) is not { } value)
            {
                return ExceptionAnswer(request, IllegalAddress);
            }

            if (isBits)
            {
                data[i / 8] |= (byte)(value << (i % 8));
            }
            else
            {
                BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(i * 2), value);
            }
        }

        return [request.Function, (byte)data.Length, .. data];
    }

    private static byte[] ExceptionAnswer(SimulatedRequest request, byte code) => [(byte)(request.Function | 0x80), code];
}
