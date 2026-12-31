using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class SimulatorProgramTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "TCP-34 the simulator program listens only on the loopback address, on the given port, and prints what it serves")]
    public async Task ServesGivenPort()
    {
        var port = FreePort();
        using var program = Process.Start(new ProcessStartInfo("dotnet", [typeof(SimulatedServer).Assembly.Location, $"{port}"]) { RedirectStandardOutput = true })!;
        try
        {
            var printed = "";
            while (!printed.Contains("Ctrl+C", StringComparison.Ordinal))
            {
                printed += await program.StandardOutput.ReadLineAsync(Token) ?? throw new InvalidOperationException("The program ended: " + printed);
                printed += "\n";
            }

            Assert.Contains($"127.0.0.1, port {port},", printed);
            Assert.Matches("Coils +0 to 1999 +1 at even addresses", printed);
            Assert.Matches("Discrete inputs +0 to 1999 +1 at multiples of 3", printed);
            Assert.Matches("Holding registers +0 to 199 +the address itself, except 0 = 4660 and 1 = 65531", printed);
            Assert.Matches("Input registers +0 to 199 +1000 \\+ the address", printed);

            Assert.Matches("300, 302, 304, 306 +the float 123.456 in the orders ABCD, CDAB, BADC and DCBA", printed);
            Assert.Matches("330 +a counter that changes every second", printed);
            Assert.Matches("340 +a temperature that goes from 75 to 85 and back every 20 seconds", printed);
            Assert.Matches("Coils .*, except 100, which changes every 10 seconds", printed);

            var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Where(endpoint => endpoint.Port == port);
            Assert.Equal([IPAddress.Loopback], listeners.Select(endpoint => endpoint.Address));
        }
        finally
        {
            program.Kill();
        }
    }

    [Fact(DisplayName = "ALERT-20 the simulator has a coil that changes every 10 s and a temperature that crosses 80 and goes back below 78")]
    public void ChangesValues() => Assert.Equal(
        [(0, 75, 0), (5, 80, 0), (9, 84, 0), (10, 85, 1), (15, 80, 1), (19, 76, 1), (20, 75, 0)],
        new[] { 0, 5, 9, 10, 15, 19, 20 }.Select(ProcessValues.At).Select(values => ((int)values.Counter, (int)values.Temperature, (int)values.Alarm)));

    [Fact(DisplayName = "TCP-34 the simulator uses port 5020 when none is given and refuses what is not a port")]
    public void ChoosesPort()
    {
        Assert.Equal(5020, SimulatorCommand.PortOf([]));
        Assert.Equal(1502, SimulatorCommand.PortOf(["1502"]));
        Assert.All(["0", "65536", "x", "-1"], entered => Assert.Null(SimulatorCommand.PortOf([entered])));
    }

    [Fact(DisplayName = "TCP-34 LIVE-53 the simulator answers late when a second argument asks for it")]
    public async Task AnswersLate()
    {
        Assert.Equal([0, 0, 40], new string[][] { [], ["1502"], ["1502", "40"] }.Select(SimulatorCommand.DelayOf));
        Assert.All(["60001", "x", "-1"], entered => Assert.Null(SimulatorCommand.DelayOf(["1502", entered])));
        Assert.Equal(1502, SimulatorCommand.PortOf(["1502", "40"]));
        Assert.Null(SimulatorCommand.PortOf(["1502", "40", "1"]));

        using var probe = SimulatedServer.Start();
        var port = probe.Port;
        probe.Dispose();
        using var output = new StringWriter();
        using var server = SimulatorCommand.Start([$"{port}", "40"], output)!;
        Assert.Contains("after 40 ms", output.ToString(), StringComparison.Ordinal);
        var start = Stopwatch.GetTimestamp();
        Assert.IsType<SimulatedReply.Normal>(await server.Behavior(null!));
        Assert.InRange(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 30, 30_000);
    }

    [Fact(DisplayName = "TCP-34 the printed values are the ones served")]
    public void ServesPrintedValues()
    {
        Assert.Equal<ushort?>([1, 0, 1, 0, null], Values(1, 0, 1, 1998, 1999, 2000));
        Assert.Equal<ushort?>([1, 0, 0, 1, null], Values(2, 0, 1, 2, 1998, 2000));
        Assert.Equal<ushort?>([4660, 65531, 2, 199, null], Values(3, 0, 1, 2, 199, 200));
        Assert.Equal<ushort?>([1000, 1199, null], Values(4, 0, 199, 200));
    }

    private static IEnumerable<ushort?> Values(byte function, params int[] addresses) =>
        addresses.Select(address => SimulatedMemory.Read(function, address));

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
