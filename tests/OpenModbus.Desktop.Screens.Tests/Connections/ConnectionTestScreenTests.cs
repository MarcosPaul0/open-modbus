using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ConnectionTestScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "TCP-04 clicking Test connection reads holding register 0 of the entered Unit ID over a new connection and closes it")]
    public async Task TestsOverNewConnection()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        await run.ReadAsync();
        run.Type("Unit", "9");

        await run.TestAsync();

        Assert.Equal(new SimulatedRequest(2, 9, 3, 0, 1), run.Server.Requests[^1]);
        Assert.Equal(2, run.Server.Requests.Count);
        await run.Server.WaitForDeparturesAsync(2, Token);
        AssertResult(run, "Connection successful");
    }

    [AvaloniaTheory(DisplayName = "TCP-05 a device that answers with an exception passes the test, and TCP-06 a gateway exception fails it")]
    [InlineData(0x02, "Connection successful")]
    [InlineData(0x0A, "The connection test failed. Exception 0A: Gateway path unavailable")]
    [InlineData(0x0B, "The connection test failed. Exception 0B: Gateway target device failed to respond")]
    public async Task JudgesException(byte code, string message)
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.DeviceException(code));

        await run.TestAsync();

        AssertResult(run, message);
    }

    [AvaloniaFact(DisplayName = "TCP-07 a silent device is reported with its Unit ID and the timeout")]
    public async Task ReportsSilence()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Unit", "12");
        run.Type("Timeout", "150");
        run.Server.StaySilent();

        await run.ClickAndTimeOutAsync("Test", 150);

        AssertResult(run, "Connected, but Unit ID 12 did not answer within 150 ms");
    }

    [AvaloniaFact(DisplayName = "TCP-23 clicking Cancel stops a test, and TCP-12 no read starts meanwhile")]
    public async Task Cancels()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Timeout", "60000");
        run.Server.StaySilent();
        run.Click("Test");
        await run.Server.WaitForRequestsAsync(1, Token);
        Assert.NotEmpty(run.TextsOf("Running"));
        Assert.False(run.Find<Control>("Test").IsEffectivelyEnabled);
        run.Click("Read");
        Assert.Single(run.Server.Requests);

        run.Click("Cancel");
        await run.ViewModel.TestCommand.ExecutionTask!;

        AssertResult(run, "Cancelled");
        await run.Server.WaitForDeparturesAsync(1, Token);
    }

    [AvaloniaFact(DisplayName = "TCP-02 testing with wrong fields shows the accepted values, contacts no server and ignores the range")]
    public async Task Validates()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Unit", "300");
        run.Type("Quantity", "0");
        await run.TestAsync();
        Assert.Equal("From 0 to 255", run.ErrorOf("Unit"));
        Assert.Equal(0, run.Server.AcceptedConnections);

        run.Type("Unit", "1");
        await run.TestAsync();
        AssertResult(run, "Connection successful");
    }

    private static void AssertResult(ScreenRun run, string message)
    {
        Assert.Equal([message], run.TextsOf("Message"));
        Assert.Equal("Disconnected", run.Find<Badge>("ConnectionState").Text);
    }
}
