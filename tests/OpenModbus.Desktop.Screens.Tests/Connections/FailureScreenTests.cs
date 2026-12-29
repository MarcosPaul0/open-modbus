using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class FailureScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "TCP-22 the window shows that a read is running and still answers the user, and TCP-12 refuses another read")]
    public async Task StaysResponsive()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Timeout", "60000");
        Assert.Empty(run.TextsOf("Running"));
        run.Server.StaySilent();

        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);

        Assert.Equal(["Waiting for the device…"], run.TextsOf("Running"));
        run.Type("Quantity", "42");
        Assert.Equal("42", run.Find<TextBox>("Quantity").Text);
        Assert.False(run.Find<Control>("Read").IsEffectivelyEnabled);
        Assert.False(run.Find<Control>("Disconnect").IsEffectivelyEnabled);
        run.Click("Read");
        Assert.Single(run.Server.Requests);
        Assert.Equal(0, run.Server.OverlappingRequests);

        // Nothing may outlive the window of the test.
        run.Click("Cancel");
        await run.ViewModel.ReadCommand.ExecutionTask!;
    }

    [AvaloniaFact(DisplayName = "TCP-23 clicking Cancel stops the read, closes the connection and shows Cancelled")]
    public async Task Cancels()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Timeout", "60000");
        run.Server.StaySilent();
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);

        run.Click("Cancel");
        await run.ViewModel.ReadCommand.ExecutionTask!;

        AssertFailed(run, "Cancelled");
        Assert.Empty(run.TextsOf("Running"));
        await run.Server.WaitForDeparturesAsync(1, Token);
    }

    [AvaloniaFact(DisplayName = "TCP-24 a device that does not answer is reported with the timeout that was used, and TCP-21 its connection is closed")]
    public async Task ReportsTimeout()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Timeout", "100");
        run.Server.StaySilent();

        await run.ClickAndTimeOutAsync("Read", 100);
        run.Type("Timeout", "5000");

        AssertFailed(run, "The device did not answer within 100 ms");
        await run.Server.WaitForDeparturesAsync(1, Token);
    }

    [AvaloniaFact(DisplayName = "TCP-25 a refused, a closed and a malformed answer have different messages, and TCP-27 the next read reconnects")]
    public async Task ReportsCauses()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());
        await run.ReadAsync();
        AssertFailed(run, "The server closed the connection");

        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Raw(3, 2, 0, 1));
        await run.ReadAsync();
        AssertFailed(run, "The response of the device is malformed");

        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());
        await run.ReadAsync();
        Assert.Equal(10, run.Rows.Count);
        Assert.Equal(3, run.Server.AcceptedConnections);

        using var port = new RefusingPort();
        run.Type("Port", $"{port.Number}");
        await run.ReadAsync();
        AssertFailed(run, "The server refused the connection");
    }

    private static void AssertFailed(ScreenRun run, string message)
    {
        Assert.Equal([message], run.TextsOf("Message"));
        Assert.Equal("Disconnected", run.Find<Badge>("ConnectionState").Text);
        Assert.Empty(run.Rows);
    }
}
