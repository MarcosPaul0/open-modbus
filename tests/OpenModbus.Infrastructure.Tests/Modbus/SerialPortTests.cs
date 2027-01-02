using System.Diagnostics;
using System.IO.Ports;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;
using OpenModbus.Infrastructure.Modbus;
using OpenModbus.Simulator;

namespace OpenModbus.Infrastructure.Tests.Modbus;

/// <summary>The real library over a virtual port that the test makes, which only Linux has.</summary>
public sealed class SerialPortTests
{
    private readonly ModbusConnector _connector;
    private Exception? _refusal;

    public SerialPortTests()
    {
        var open = new SerialTransportFactory(TimeProvider.System).OpenPort;
        _connector = new([new SerialTransportFactory(TimeProvider.System) { OpenPort = line => Open(open, line) }], TimeProvider.System);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "RTU-20 RTU-60 a serial port of the system reads the four types of data")]
    public async Task ReadsRealPort()
    {
        using var port = CreatePort();
        using var device = SimulatedSerialDevice.Start(port);
        using var connection = await OpenAsync(port.PortName);

        foreach (var (function, area) in new[] { ModbusArea.Coils, ModbusArea.DiscreteInputs, ModbusArea.HoldingRegisters, ModbusArea.InputRegisters }.Index())
        {
            var values = Assert.IsType<ReadOutcome.Values>(await ReadAsync(connection, area)).Items;

            Assert.Equal(Enumerable.Range(0, 100).Select(address => SimulatedMemory.Read((byte)(function + 1), address)!.Value), values);
        }
    }

    [Fact(DisplayName = "RTU-26 a port that was closed can be opened again at once")]
    public async Task ReleasesPort()
    {
        using var port = CreatePort();
        using var device = SimulatedSerialDevice.Start(port);
        for (var time = 0; time < 3; time++)
        {
            // A virtual port ignores the parity. Debian and Ubuntu refuse that when nothing else changes, as in the second time.
            using var connection = await OpenAsync(port.PortName, SerialParity.None);
            Assert.IsType<ReadOutcome.Values>(await ReadAsync(connection, ModbusArea.Coils));
        }
    }

    [Fact(DisplayName = "RTU-60 RTU-61 the program serves the same values over a serial port, tells its settings and may answer late")]
    public async Task ProgramServesPort()
    {
        using var line = CreatePort();
        using var output = new StringWriter();
        using var device = SimulatorCommand.Start([line.PortName, "40"], output)!;
        var start = Stopwatch.GetTimestamp();

        await line.WriteAsync(SimulatedSerialDevice.Frame(1, 3, 0, 0, 0, 2), Token);
        var answer = new byte[9];
        await line.ReadExactlyAsync(answer, Token);

        Assert.Equal(SimulatedSerialDevice.Frame(1, 3, 4, 0x12, 0x34, 0xFF, 0xFB), answer);
        Assert.InRange(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 30, 30_000);
        Assert.Contains($"serial port {line.PortName}, at 19200 bps, 8 data bits, even parity and 1 stop bit (8E1). It answers any Unit ID, after 40 ms.", output.ToString(), StringComparison.Ordinal);
        Assert.Matches("Holding registers +0 to 199 +the address itself, except 0 = 4660 and 1 = 65531", output.ToString());
    }

    [Fact(DisplayName = "RTU-61 the program tells why it cannot open a serial port, and ends with exit code 1")]
    public async Task ProgramTellsWhy()
    {
        using var program = Process.Start(new ProcessStartInfo("dotnet", [typeof(SimulatedDevice).Assembly.Location, "/dev/no-such-port"]) { RedirectStandardOutput = true })!;

        var printed = await program.StandardOutput.ReadToEndAsync(Token);
        await program.WaitForExitAsync(Token);

        Assert.Contains("Port /dev/no-such-port cannot be used: ", printed, StringComparison.Ordinal);
        Assert.Equal(1, program.ExitCode);
    }

    private static PseudoTerminal CreatePort()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux has virtual ports that a program can make.");
        return new PseudoTerminal();
    }

    private async Task<IModbusConnection> OpenAsync(string port, SerialParity parity = SerialParity.Even)
    {
        var outcome = await _connector.ConnectAsync(SerialSamples.Settings(port, parity: parity), Token);
        Assert.True(outcome is ConnectOutcome.Opened, $"{port}: {outcome} {_refusal}");
        return ((ConnectOutcome.Opened)outcome).Connection;
    }

    // The product keeps only the meaning of a refusal, and a test that fails needs its reason.
    private SerialPort Open(Func<SerialLine, SerialPort> open, SerialLine line)
    {
        try
        {
            return open(line);
        }
        catch (Exception refusal)
        {
            _refusal = refusal;
            throw;
        }
    }

    private static async Task<ReadOutcome> ReadAsync(IModbusConnection connection, ModbusArea area)
    {
        var settings = SerialSamples.Settings();
        return (await connection.ReadAsync(settings.Unit, SerialSamples.Range(area, 0, 100), settings.Timeout, Token)).Outcome;
    }
}
