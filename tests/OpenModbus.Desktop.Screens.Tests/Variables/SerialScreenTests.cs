using System.IO.Ports;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Screens.Reading;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

/// <summary>The whole application over a virtual port that the test makes, which only Linux has.</summary>
public sealed class SerialScreenTests : IDisposable
{
    private const string Port = "The serial port ";

    private readonly PseudoTerminal? _port = OperatingSystem.IsLinux() ? new() : null;
    private readonly SimulatedSerialDevice? _device;

    public SerialScreenTests() => _device = _port is null ? null : SimulatedSerialDevice.Start(_port);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string PortName => _port!.PortName;

    private SimulatedSerialDevice Device => _device!;

    public void Dispose() => _device?.Dispose();

    [AvaloniaFact(DisplayName = "RTU-11 RTU-20 RTU-23 RTU-26 the user connects over a serial port, reads and observes, and leaves the port free")]
    public async Task ReadsAndLeaves()
    {
        using var run = Create();
        await run.StoreSerialAsync(PortName);

        await run.ConnectStoredAsync("Meter");

        Assert.Equal("Connected", State(run));
        Assert.Equal([$"{PortName} · 19200 8E1 · Unit ID 1"], run.TextsOf("Server"));
        Assert.Equal((3, 0, 1), Assert.Single(Device.Requests) is var proof ? (proof.Function, proof.Address, proof.Quantity) : default);
        run.ShowReading();
        run.Type("Address", "5");
        run.Type("Quantity", "2");
        await run.ReadAsync();
        Assert.Equal([5, 6], run.Rows.Select(row => (int)((RegisterReadRow)row).Value.Unsigned));
        run.ShowVariables();
        await run.CreateVariableAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");

        await run.LeaveAsync();

        Assert.Equal(["Meter"], run.Connections);
        AssertFree();
        await run.ConnectStoredAsync("Meter");
        Assert.Equal("Connected", State(run));
    }

    [AvaloniaFact(DisplayName = "RTU-28 over a serial port neighbors are read together, a refused group is divided, and what is paused is not read")]
    public async Task Observes()
    {
        using var run = Create();
        await run.StoreSerialAsync(PortName);
        await run.StoreVariablesAsync(["Level", "Pump"]);
        run.ViewModel.Refresh();
        Device.Behavior = request => Task.FromResult<SimulatedReply>(request.Quantity == 2 && request.Address == 1 ? new SimulatedReply.DeviceException(2) : new SimulatedReply.Normal());

        await run.ConnectStoredAsync("Meter");
        await run.UntilValueAsync("Level", "65531");
        await run.UntilValueAsync("Pump", "2");
        Assert.Equal([(0, 1), (1, 2), (1, 1), (2, 1)], Device.Requests.Take(4).Select(request => (request.Address, request.Quantity)));

        run.Pick("PauseAll");
        var before = Device.Requests.Count;
        run.Time.Advance(TimeSpan.FromMinutes(1));
        await run.CreateVariableAsync("Far", "90");
        await run.UntilValueAsync("Far", "90");
        Assert.DoesNotContain(Device.Requests.Skip(before), request => request.Address is 1 or 2);
    }

    [AvaloniaTheory(DisplayName = "RTU-24 a device that does not answer, or a gateway without it, leaves the user on the list with the name and the reason, and the port free")]
    [InlineData(null, "\"Meter\" was not connected. The device did not answer within 500 ms.", 3)]
    [InlineData((byte)0x0B, "\"Meter\" was not connected. The gateway did not reach the device.", 1)]
    public async Task StaysOnList(byte? exception, string message, int requests)
    {
        using var run = Create();
        await run.StoreSerialAsync(PortName, timeout: 500);
        Device.StaySilent();
        if (exception is { } code)
        {
            Device.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.DeviceException(code));
        }

        var connecting = run.ConnectStoredAsync("Meter");
        await TimeOutAsync(run, exception is null ? requests : 0);
        await connecting;

        Assert.Equal([message], run.TextsOf("Message"));
        Assert.Equal(["Meter"], run.Connections);
        Assert.Equal(requests, Device.Requests.Count);
        AssertFree();
    }

    [AvaloniaFact(DisplayName = "RTU-25 a test reads holding register 0 over the typed port and releases it, and tells when nobody answers")]
    public async Task Tests()
    {
        using var run = Create();
        run.Time.SkipsSilence = true;
        run.Pick("NewConnection");
        run.TypeSerial(PortName);
        run.Type("RtuUnit", "9");
        await run.TestAsync();

        Assert.Equal(["Connection successful"], run.TextsOf("EditorMessage"));
        Assert.Equal(new SimulatedRequest(1, 9, 3, 0, 1), Assert.Single(Device.Requests));
        AssertFree();

        Device.StaySilent();
        var testing = run.TestAsync();
        await TimeOutAsync(run, 3, before: 1);
        await testing;
        Assert.Equal(["Connected, but Unit ID 9 did not answer within 1000 ms"], run.TextsOf("EditorMessage"));
        Assert.Equal(4, Device.Requests.Count);
        AssertFree();
    }

    [AvaloniaFact(DisplayName = "RTU-26 RTU-27 while the device does not answer the user cancels the connection, and the port is free at once")]
    public async Task CancelsConnection()
    {
        using var run = Create();
        await run.StoreSerialAsync(PortName);
        Device.StaySilent();
        var connecting = run.ConnectStoredAsync("Meter");
        await Device.WaitForRequestsAsync(1, Token);

        run.Pick("Cancel");
        await connecting;

        Assert.Equal(["Cancelled"], run.TextsOf("Message"));
        AssertFree();
    }

    [AvaloniaFact(DisplayName = "RTU-26 RTU-27 while a request repeats the user works on, and may return to the list, which frees the port")]
    public async Task LeavesWhileRepeating()
    {
        using var run = await ObserveAsync();
        Device.StaySilent();
        var before = Device.Requests.Count;
        await run.Time.NextCycleAsync(Token);
        await TimeOutAsync(run, 1, before);
        await Device.WaitForRequestsAsync(before + 2, Token);

        run.ShowReading();
        run.ShowVariables();
        Assert.Equal(("7", "Connected"), (run.ValueOf("Level"), State(run)));
        await run.LeaveAsync();

        Assert.Equal(["Meter"], run.Connections);
        AssertFree();
    }

    [AvaloniaFact(DisplayName = "RTU-32 a corrupted answer is not shown and changes nothing on screen, and the repetition gives the value")]
    public async Task HidesNoise()
    {
        using var run = await ObserveAsync();
        Device.Set(3, 7, 9);
        var count = 0;
        Device.Behavior = _ => Task.FromResult<SimulatedReply>(++count <= 2 ? new SimulatedReply.Damaged() : new SimulatedReply.Normal());

        await run.Time.NextCycleAsync(Token);
        await run.UntilValueAsync("Level", "9");

        Assert.Equal(3, count);
        Assert.Equal("Connected", State(run));
        Assert.False(run.IsShown("DropNotice"));
    }

    [AvaloniaFact(DisplayName = "RTU-35 RTU-38 a port that disappears is told by its name, and the application tries to open it again")]
    public async Task TellsLostPort()
    {
        using var run = await ObserveAsync();
        _port!.Dispose();

        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => run.TextsOf("DropReason") is [not null]);

        Assert.Equal([$"The connection dropped while \"Level\" was being read. {Port}{PortName} disappeared."], run.TextsOf("DropReason"));
        Assert.Equal(("7", "Out of date", "Reconnecting"), (run.ValueOf("Level"), run.StateOf("Level"), State(run)));
        await run.ReconnectAsync();
        Assert.Equal([$"Could not reconnect. {Port}{PortName} does not exist. Attempt 2 of 20 in 2 s"], run.TextsOf("ReconnectProgress"));
    }

    [AvaloniaFact(DisplayName = "RTU-38 RTU-39 a port that does not exist, is in use or is forbidden has its own message, with its name")]
    public async Task TellsWhyPortDoesNotOpen()
    {
        using var run = Create();
        await run.StoreSerialAsync("/dev/no-such-port", "Missing");
        await run.StoreSerialAsync(PortName);

        await run.ConnectStoredAsync("Missing");
        Assert.Equal([$"\"Missing\" was not connected. {Port}/dev/no-such-port does not exist."], run.TextsOf("Message"));

        using (var other = new SerialPort(PortName))
        {
            other.Open();
            await run.ConnectStoredAsync("Meter");
            Assert.Equal([$"\"Meter\" was not connected. {Port}{PortName} is in use by another program."], run.TextsOf("Message"));
        }

        if (!OperatingSystem.IsLinux() || Environment.UserName == "root")
        {
            // Nothing is forbidden to root.
            return;
        }

        File.SetUnixFileMode(PortName, UnixFileMode.None);
        await run.ConnectStoredAsync("Meter");
        Assert.Equal([$"\"Meter\" was not connected. There is no permission to use the serial port {PortName}. On Linux, your user must belong to the group that owns the port."], run.TextsOf("Message"));
    }

    private static string? State(ScreenRun run) => run.Find<Badge>("ConnectionState").Text;

    private static ScreenRun Create()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux has virtual ports that a program can make.");
        return new ScreenRun();
    }

    /// <summary>Connects and observes one variable, until its first value.</summary>
    private async Task<ScreenRun> ObserveAsync()
    {
        var run = Create();
        await run.StoreSerialAsync(PortName);
        await run.ConnectStoredAsync("Meter");
        await run.CreateVariableAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        return run;
    }

    /// <summary>Lets that many requests pass their timeout, one after the other.</summary>
    private async Task TimeOutAsync(ScreenRun run, int requests, int before = 0)
    {
        for (var request = 1; request <= requests; request++)
        {
            await Device.WaitForRequestsAsync(before + request, Token);
            run.Time.Advance(TimeSpan.FromSeconds(61));
        }
    }

    /// <summary>Another program can open the port, which closes in the background.</summary>
    private void AssertFree()
    {
        Assert.True(SpinWait.SpinUntil(CanOpen, TimeSpan.FromSeconds(10)));

        bool CanOpen()
        {
            try
            {
                using var other = new SerialPort(PortName);
                other.Open();
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
