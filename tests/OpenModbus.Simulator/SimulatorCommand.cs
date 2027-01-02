using System.Globalization;
using System.IO.Ports;
using System.Net.Sockets;

namespace OpenModbus.Simulator;

/// <summary>What the program does with its arguments.</summary>
public static class SimulatorCommand
{
    public const int DefaultPort = 5020;
    public const int MaxDelay = 60_000;
    public const int BaudRate = 19_200;

    /// <summary>The port to serve, or null when the arguments are not a port.</summary>
    public static int? PortOf(IReadOnlyList<string> arguments) => arguments switch
    {
        [] => DefaultPort,
        [var entered, ..] when arguments.Count <= 2 && int.TryParse(entered, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is >= 1 and <= 65_535 => port,
        _ => null,
    };

    /// <summary>The serial port to serve, or null when the first argument is a number or there are too many.</summary>
    public static string? SerialPortOf(IReadOnlyList<string> arguments) =>
        arguments is [var entered, ..] && arguments.Count <= 2 && !long.TryParse(entered, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _) ? entered : null;

    /// <summary>The milliseconds before each answer, or null when the second argument is not that.</summary>
    public static int? DelayOf(IReadOnlyList<string> arguments) => arguments switch
    {
        [] or [_] => 0,
        [_, var entered] when int.TryParse(entered, NumberStyles.None, CultureInfo.InvariantCulture, out var delay) && delay <= MaxDelay => delay,
        _ => null,
    };

    /// <summary>Starts the device and describes it, or explains why it cannot start.</summary>
    public static SimulatedDevice? Start(IReadOnlyList<string> arguments, TextWriter output)
    {
        var serialPort = SerialPortOf(arguments);
        if (serialPort is null && PortOf(arguments) is null || DelayOf(arguments) is not { } delay)
        {
            output.WriteLine("""
                Usage: OpenModbus.Simulator [port from 1 to 65535] [milliseconds before each answer, up to 60000]
                       OpenModbus.Simulator <serial port> [milliseconds before each answer, up to 60000]
                """);
            return null;
        }

        try
        {
            var late = delay > 0 ? $", after {delay} ms" : "";
            var (device, title) = serialPort is null ? StartTcp(PortOf(arguments)!.Value, late) : StartSerial(serialPort, late);
            ProcessValues.Serve(device);
            if (delay > 0)
            {
                device.Behavior = async _ =>
                {
                    await Task.Delay(delay);
                    return new SimulatedReply.Normal();
                };
            }

            output.WriteLine($"""
                {title}

                Coils              0 to {SimulatedMemory.Bits - 1}   1 at even addresses, 0 at odd ones, except {ProcessValues.Alarm}, which changes every 10 seconds
                Discrete inputs    0 to {SimulatedMemory.Bits - 1}   1 at multiples of 3, 0 elsewhere
                Holding registers  0 to {SimulatedMemory.Registers - 1}    the address itself, except 0 = 4660 and 1 = 65531
                Input registers    0 to {SimulatedMemory.Registers - 1}    1000 + the address

                Holding registers with the values of a process:
                {ProcessValues.Floats}, {ProcessValues.Floats + 2}, {ProcessValues.Floats + 4}, {ProcessValues.Floats + 6}  the float 123.456 in the orders ABCD, CDAB, BADC and DCBA
                {ProcessValues.Text}                 the text BOILER-01, in 5 registers
                {ProcessValues.LargestSigned}                 the largest signed integer of 64 bits
                {ProcessValues.LargestUnsigned}                 the largest unsigned integer of 64 bits
                {ProcessValues.Counter}                 a counter that changes every second
                {ProcessValues.Temperature}                 a temperature that goes from 75 to 85 and back every 20 seconds
                {ProcessValues.Total}                 the integer 70000, in 32 bits

                Any other address answers with exception 02. Press Ctrl+C to stop.
                """);
            return device;
        }
        catch (Exception error) when (error is SocketException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            output.WriteLine($"Port {arguments.FirstOrDefault() ?? $"{DefaultPort}"} cannot be used: {error.Message}");
            return null;
        }
    }

    private static (SimulatedDevice Device, string Title) StartTcp(int port, string late)
    {
        var server = SimulatedServer.Start(port);
        return (server, $"Modbus TCP simulator on {SimulatedServer.Host}, port {server.Port}, only for this computer. It answers any Unit ID{late}.");
    }

    private static (SimulatedDevice Device, string Title) StartSerial(string name, string late)
    {
        var port = new SerialPort(name, BaudRate, Parity.Even, 8, StopBits.One);
        port.Open();
        return (SimulatedSerialDevice.Start(port.BaseStream), $"Modbus RTU simulator on the serial port {name}, at {BaudRate} bps, 8 data bits, even parity and 1 stop bit (8E1). It answers any Unit ID{late}.");
    }
}
