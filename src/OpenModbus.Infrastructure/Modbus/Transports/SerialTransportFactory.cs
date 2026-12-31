using System.Collections.Concurrent;
using System.IO.Ports;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Modbus;

internal sealed class SerialTransportFactory(TimeProvider timeProvider) : ITransportFactory
{
    // What the system says inside the refusal of the library, on Linux and macOS.
    private const int PermissionDenied = 13;
    private const int NotATerminal = 25;

    // Windows does not tell COM3 from com3.
    private static readonly StringComparer _sameName = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly ConcurrentDictionary<string, Task> _closing = new(_sameName);
    private readonly ConcurrentDictionary<string, QuietLine> _quiet = new(_sameName);

    /// <summary>Opens the port. A test replaces it to cause what a virtual port cannot.</summary>
    internal Func<SerialLine, SerialPort> OpenPort { get; init; } = Open;

    public Type SettingsType => typeof(RtuSettings);

    public async Task<IChannel> OpenChannelAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        var line = ((RtuSettings)settings).Line;

        // The same port may still be closing.
        await _closing.GetValueOrDefault(line.Port.Value, Task.CompletedTask).WaitAsync(cancellationToken).ConfigureAwait(false);

        // The system opens a port without a token and may take long.
        var opening = Task.Run(() => new SerialChannel(OpenPort(line)), CancellationToken.None);
        try
        {
            var channel = await opening.WaitAsync(cancellationToken).ConfigureAwait(false);
            _closing[line.Port.Value] = channel.Closed;
            return channel;
        }
        catch (OperationCanceledException)
        {
            _closing[line.Port.Value] = DiscardAsync(opening);
            throw;
        }
    }

    public IFrameExchange CreateExchange(IChannel channel, ConnectionSettings settings)
    {
        var line = ((RtuSettings)settings).Line;
        return new RtuExchange((ISerialChannel)channel, line, _quiet.GetOrAdd(line.Port.Value, _ => new(timeProvider)), timeProvider);
    }

    public ConnectionFailure? FailureOf(Exception error, bool isOpening) => (isOpening, error) switch
    {
        (true, FileNotFoundException or ArgumentException) => ConnectionFailure.PortNotFound,
        (true, UnauthorizedAccessException { InnerException.HResult: PermissionDenied }) => ConnectionFailure.PortDenied,
        (true, UnauthorizedAccessException { InnerException.HResult: NotATerminal }) => ConnectionFailure.PortNotFound,
        (true, UnauthorizedAccessException) => ConnectionFailure.PortInUse,
        (true, IOException or InvalidOperationException) => ConnectionFailure.Other,
        (false, IOException or InvalidOperationException or UnauthorizedAccessException) => ConnectionFailure.PortLost,
        _ => null,
    };

    private static SerialPort Open(SerialLine line)
    {
        // The library tells a missing port and a busy one with the same error.
        var name = line.Port.Value;
        if (!Exists(name))
        {
            throw new FileNotFoundException("No serial port has this name.", name);
        }

        var port = new SerialPort(name, line.Speed.Value, ParityOf(line.Parity), SerialLine.DataBits, line.StopBits == Domain.Connections.StopBits.Two ? System.IO.Ports.StopBits.Two : System.IO.Ports.StopBits.One);
        try
        {
            port.Open();
            return port;
        }
        catch
        {
            port.Dispose();
            throw;
        }
    }

    // The list of the system has every port on Windows, and misses the virtual ones elsewhere.
    private static bool Exists(string name) =>
        OperatingSystem.IsWindows() ? SerialPort.GetPortNames().Contains(name, StringComparer.OrdinalIgnoreCase) : File.Exists(name);

    private static Parity ParityOf(SerialParity parity) => parity switch
    {
        SerialParity.Even => Parity.Even,
        SerialParity.Odd => Parity.Odd,
        _ => Parity.None,
    };

    private static async Task DiscardAsync(Task<SerialChannel> opening)
    {
        try
        {
            var late = await opening.ConfigureAwait(false);
            late.Dispose();
            await late.Closed.ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            // It did not open, and nobody waits for the reason any more.
        }
    }
}
