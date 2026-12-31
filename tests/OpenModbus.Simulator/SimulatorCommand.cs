using System.Globalization;
using System.Net.Sockets;

namespace OpenModbus.Simulator;

/// <summary>What the program does with its arguments.</summary>
public static class SimulatorCommand
{
    public const int DefaultPort = 5020;
    public const int MaxDelay = 60_000;

    /// <summary>The port to serve, or null when the arguments are not a port.</summary>
    public static int? PortOf(IReadOnlyList<string> arguments) => arguments switch
    {
        [] => DefaultPort,
        [var entered, ..] when arguments.Count <= 2 && int.TryParse(entered, NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is >= 1 and <= 65_535 => port,
        _ => null,
    };

    /// <summary>The milliseconds before each answer, or null when the second argument is not that.</summary>
    public static int? DelayOf(IReadOnlyList<string> arguments) => arguments switch
    {
        [] or [_] => 0,
        [_, var entered] when int.TryParse(entered, NumberStyles.None, CultureInfo.InvariantCulture, out var delay) && delay <= MaxDelay => delay,
        _ => null,
    };

    /// <summary>Starts the server and describes it, or explains why it cannot start.</summary>
    public static SimulatedServer? Start(IReadOnlyList<string> arguments, TextWriter output)
    {
        if (PortOf(arguments) is not { } port || DelayOf(arguments) is not { } delay)
        {
            output.WriteLine("Usage: OpenModbus.Simulator [port from 1 to 65535] [milliseconds before each answer, up to 60000]");
            return null;
        }

        try
        {
            var server = SimulatedServer.Start(port);
            ProcessValues.Serve(server);
            if (delay > 0)
            {
                server.Behavior = async _ =>
                {
                    await Task.Delay(delay);
                    return new SimulatedReply.Normal();
                };
            }

            output.WriteLine($"""
                Modbus TCP simulator on {SimulatedServer.Host}, port {server.Port}, only for this computer. It answers any Unit ID{(delay > 0 ? $", after {delay} ms" : "")}.

                Coils              0 to {SimulatedMemory.Bits - 1}   1 at even addresses, 0 at odd ones
                Discrete inputs    0 to {SimulatedMemory.Bits - 1}   1 at multiples of 3, 0 elsewhere
                Holding registers  0 to {SimulatedMemory.Registers - 1}    the address itself, except 0 = 4660 and 1 = 65531
                Input registers    0 to {SimulatedMemory.Registers - 1}    1000 + the address

                Holding registers with the values of a process:
                {ProcessValues.Floats}, {ProcessValues.Floats + 2}, {ProcessValues.Floats + 4}, {ProcessValues.Floats + 6}  the float 123.456 in the orders ABCD, CDAB, BADC and DCBA
                {ProcessValues.Text}                 the text BOILER-01, in 5 registers
                {ProcessValues.LargestSigned}                 the largest signed integer of 64 bits
                {ProcessValues.LargestUnsigned}                 the largest unsigned integer of 64 bits
                {ProcessValues.Counter}                 a counter that changes every second
                {ProcessValues.Total}                 the integer 70000, in 32 bits

                Any other address answers with exception 02. Press Ctrl+C to stop.
                """);
            return server;
        }
        catch (SocketException error)
        {
            output.WriteLine($"Port {port} cannot be used: {error.Message}");
            return null;
        }
    }
}
