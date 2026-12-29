using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace OpenModbus.Simulator;

/// <summary>
/// A Modbus TCP server on the loopback address. It is written without FluentModbus,
/// so that the product's client is not tested against its own library.
/// </summary>
public sealed class SimulatedServer : IDisposable
{
    public const string Host = "127.0.0.1";

    private const byte IllegalFunction = 1;
    private const byte IllegalAddress = 2;
    private const byte IllegalValue = 3;

    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentQueue<SimulatedRequest> _requests = new();

    private readonly ConcurrentDictionary<(byte Function, int Address), ushort> _replaced = new();

    private readonly SemaphoreSlim _arrived = new(0);
    private readonly SemaphoreSlim _left = new(0);
    private TcpClient? _lastClient;
    private int _departures;
    private int _overlappingRequests;
    private int _acceptedConnections;

    private SimulatedServer(int port)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = AcceptAsync();
    }

    public int Port { get; }

    public IReadOnlyList<SimulatedRequest> Requests => [.. _requests];

    /// <summary>Replaces the normal answers. It may wait, to keep a request pending.</summary>
    public Func<SimulatedRequest, Task<SimulatedReply>> Behavior { get; set; } =
        _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());

    public int AcceptedConnections => Volatile.Read(ref _acceptedConnections);

    /// <param name="port">0 takes any free port.</param>
    public static SimulatedServer Start(int port = 0) => new(port);

    /// <summary>How many times a client sent something while its previous request had no answer.</summary>
    public int OverlappingRequests => Volatile.Read(ref _overlappingRequests);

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

    /// <summary>Waits until that many clients left since the start.</summary>
    public async Task WaitForDeparturesAsync(int count, CancellationToken cancellationToken)
    {
        while (Volatile.Read(ref _departures) < count)
        {
            await _left.WaitAsync(cancellationToken);
        }
    }

    /// <summary>Never answers.</summary>
    public void StaySilent() => Behavior = _ => new TaskCompletionSource<SimulatedReply>().Task;

    /// <summary>Sends an answer that nobody asked for to the last client.</summary>
    public async Task SendUnrequestedAsync(params byte[] answer) =>
        await _lastClient!.GetStream().WriteAsync(Frame([0, 0, 0, 0, 0, 0, 1], answer), _stop.Token);

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Dispose();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                _lastClient = client;
                _ = ServeAsync(client, Interlocked.Increment(ref _acceptedConnections));
            }
        }
        catch (Exception error) when (error is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // The server was stopped.
        }
    }

    private async Task ServeAsync(TcpClient client, int connection)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var frame = new byte[12];
                while (true)
                {
                    await stream.ReadExactlyAsync(frame, _stop.Token);
                    var request = new SimulatedRequest(
                        connection,
                        frame[6],
                        frame[7],
                        BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(8)),
                        BinaryPrimitives.ReadUInt16BigEndian(frame.AsSpan(10)));
                    _requests.Enqueue(request);
                    _arrived.Release();
                    var reply = Behavior(request);
                    if (!reply.IsCompleted && !await WaitAsync(client, reply))
                    {
                        return;
                    }

                    if (await reply is SimulatedReply.Close)
                    {
                        return;
                    }

                    var answer = await reply switch
                    {
                        SimulatedReply.DeviceException(var code) => ExceptionAnswer(request, code),
                        SimulatedReply.Raw(var raw) => raw,
                        _ => Answer(request),
                    };
                    if (await reply is SimulatedReply.WrongHeader(var transactionOffset, var unitOffset))
                    {
                        frame[1] += transactionOffset;
                        frame[6] += unitOffset;
                    }

                    await stream.WriteAsync(Frame(frame, answer), _stop.Token);
                }
            }
            catch (Exception error) when (error is OperationCanceledException or IOException)
            {
                // The client left or the server was stopped.
            }
            finally
            {
                Interlocked.Increment(ref _departures);
                _left.Release();
            }
        }
    }

    /// <summary>Waits for a slow reply. Returns false when the client leaves first.</summary>
    private async Task<bool> WaitAsync(TcpClient client, Task<SimulatedReply> reply)
    {
        using var answered = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        try
        {
            var arrival = client.Client.ReceiveAsync(new byte[1], SocketFlags.Peek, answered.Token).AsTask();
            if (await Task.WhenAny(reply, arrival) == reply)
            {
                await answered.CancelAsync();
                return true;
            }

            if (await arrival == 0)
            {
                return false;
            }

            Interlocked.Increment(ref _overlappingRequests);
            await reply.WaitAsync(_stop.Token);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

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

    /// <summary>Adds the header: transaction ID, protocol 0, length and Unit ID.</summary>
    private static byte[] Frame(byte[] request, byte[] answer)
    {
        var length = answer.Length + 1;
        return [request[0], request[1], 0, 0, (byte)(length >> 8), (byte)length, request[6], .. answer];
    }
}
