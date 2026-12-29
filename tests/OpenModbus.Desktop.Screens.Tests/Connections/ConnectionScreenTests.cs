using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ConnectionScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "TCP-18 an invalid address shows code and description, and the next read uses the same connection")]
    public async Task ShowsException()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Address", "5000");

        await run.ReadAsync();

        Assert.Equal(["Exception 02: Illegal data address"], run.TextsOf("Message"));
        Assert.Equal("Connected", State(run));

        run.Type("Address", "0");
        await run.ReadAsync();
        Assert.Equal(10, run.Rows.Count);
        Assert.Empty(run.TextsOf("Message"));
        Assert.Equal([1, 1], run.Server.Requests.Select(request => request.Connection));
    }

    [AvaloniaTheory(DisplayName = "TCP-19 each exception is described by its name in the Modbus specification")]
    [InlineData(0x01, "Exception 01: Illegal function")]
    [InlineData(0x02, "Exception 02: Illegal data address")]
    [InlineData(0x03, "Exception 03: Illegal data value")]
    [InlineData(0x04, "Exception 04: Server device failure")]
    [InlineData(0x05, "Exception 05: Acknowledge")]
    [InlineData(0x06, "Exception 06: Server device busy")]
    [InlineData(0x08, "Exception 08: Memory parity error")]
    [InlineData(0x0A, "Exception 0A: Gateway path unavailable")]
    [InlineData(0x0B, "Exception 0B: Gateway target device failed to respond")]
    [InlineData(0x07, "Exception 07: Unknown exception")]
    [InlineData(0xFF, "Exception FF: Unknown exception")]
    public async Task DescribesException(byte code, string message)
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.DeviceException(code));

        await run.ReadAsync();

        Assert.Equal([message], run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "TCP-20 the values and the message of the previous read disappear when a read starts")]
    public async Task ClearsPreviousResult()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        await run.ReadAsync();
        Assert.Equal(10, run.Rows.Count);

        var reply = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => reply.Task;
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(2, Token);
        Assert.Empty(run.Rows);
        reply.SetResult(new SimulatedReply.DeviceException(4));
        await run.ViewModel.ReadCommand.ExecutionTask!;
        Assert.Empty(run.Rows);
        Assert.Single(run.TextsOf("Message"));

        reply = new TaskCompletionSource<SimulatedReply>();
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(3, Token);
        Assert.Empty(run.TextsOf("Message"));
        reply.SetResult(new SimulatedReply.Normal());
        await run.ViewModel.ReadCommand.ExecutionTask!;
        Assert.Equal(10, run.Rows.Count);
    }

    [AvaloniaFact(DisplayName = "TCP-26 the state is Connected after a read and the next one uses the same connection")]
    public async Task StaysConnected()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        await run.ReadAsync();
        Assert.Equal("Connected", State(run));

        await run.ReadAsync();

        Assert.Equal(1, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "TCP-29 clicking Disconnect shows Disconnected, and TCP-27 the next read opens a new connection")]
    public async Task DisconnectsAndReconnects()
    {
        using var run = new ScreenRun();
        Assert.False(run.Find<Control>("Disconnect").IsEffectivelyEnabled);
        run.PointToServer();
        await run.ReadAsync();

        run.Click("Disconnect");

        Assert.Equal("Disconnected", State(run));
        Assert.False(run.Find<Control>("Disconnect").IsEffectivelyEnabled);
        await run.ReadAsync();
        Assert.Equal("Connected", State(run));
        Assert.Equal([1, 2], run.Server.Requests.Select(request => request.Connection));
    }

    [AvaloniaFact(DisplayName = "TCP-28 a read after changing the port goes to the new server")]
    public async Task ChangesServer()
    {
        using var other = SimulatedServer.Start();
        using var run = new ScreenRun();
        run.PointToServer();
        await run.ReadAsync();

        run.Type("Port", $"{other.Port}");
        await run.ReadAsync();

        Assert.Single(run.Server.Requests);
        Assert.Single(other.Requests);
        Assert.Equal("Connected", State(run));
    }

    private static string? State(ScreenRun run) => run.Find<Badge>("ConnectionState").Text;
}
