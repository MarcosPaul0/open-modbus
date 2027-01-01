using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Reading;

public sealed class FailureScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "TCP-22 the window shows that a read is running and still answers the user, and TCP-12 refuses another read")]
    public async Task StaysResponsive()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        Assert.Empty(run.TextsOf("Running"));
        run.Server.StaySilent();

        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);

        Assert.Equal(["Waiting for the device…"], run.TextsOf("Running"));
        run.Type("Quantity", "42");
        Assert.Equal("42", run.Find<TextBox>("Quantity").Text);
        Assert.False(run.Find<Control>("Read").IsEffectivelyEnabled);
        run.Click("Read");
        Assert.Single(run.Server.Requests);
        Assert.Equal(0, run.Server.OverlappingRequests);

        // Nothing may outlive the window of the test.
        run.Click("Cancel");
        await run.Reading.ReadCommand.ExecutionTask!;
    }

    [AvaloniaFact(DisplayName = "ALERT-78 Cancel is always beside Read, and can be used only while a read is running")]
    public async Task ShowsCancel()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        Assert.True(run.IsShown("Cancel"));
        Assert.False(run.Find<Control>("Cancel").IsEffectivelyEnabled);

        run.Server.StaySilent();
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);
        Assert.True(run.Find<Control>("Cancel").IsEffectivelyEnabled);

        run.Click("Cancel");
        await run.Reading.ReadCommand.ExecutionTask!;
        Assert.True(run.IsShown("Cancel"));
        Assert.False(run.Find<Control>("Cancel").IsEffectivelyEnabled);
    }

    [AvaloniaTheory(DisplayName = "ALERT-77 going to another screen cancels the running read, keeps the connection, and the way back shows Cancelled and never its answer")]
    [InlineData("ShowVariables")]
    [InlineData("ShowAlerts")]
    public async Task StopsWhenLeavingScreen(string screen)
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        var reply = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => reply.Task;
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);

        run.Click(screen);
        await run.Reading.ReadCommand.ExecutionTask!;
        Assert.False(run.Reading.IsRunning);
        Assert.Equal("Connected", run.Find<Badge>("ConnectionState").Text);
        Assert.Empty(run.Alerts.Session.Rows);

        reply.SetResult(new SimulatedReply.Normal());
        run.ShowReading();
        Assert.Equal(["Cancelled"], run.TextsOf("Message"));
        Assert.Empty(run.Rows);

        // A read that ended stays, because there is nothing to stop.
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());
        run.Click("Read");
        await run.Reading.ReadCommand.ExecutionTask!;
        run.Click(screen);
        run.ShowReading();
        Assert.Equal(10, run.Rows.Count);
        Assert.Equal(1, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "TCP-23 ALERT-46 clicking Cancel stops the read, shows Cancelled and never its answer, and keeps the connection")]
    public async Task Cancels()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        var reply = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => reply.Task;
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);

        run.Click("Cancel");
        await run.Reading.ReadCommand.ExecutionTask!;

        AssertCancelled();
        Assert.Empty(run.TextsOf("Running"));

        // The answer of the cancelled read is not the one of the next.
        run.Server.Set(3, 0, 11);
        run.Type("Quantity", "1");
        run.Click("Read");
        AssertRunning();
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());
        reply.SetResult(new SimulatedReply.Normal());
        await run.Reading.ReadCommand.ExecutionTask!;
        Assert.Single(run.Rows);
        Assert.Equal(2, run.Server.Requests.Count);
        Assert.Equal(1, run.Server.AcceptedConnections);

        void AssertCancelled()
        {
            Assert.Equal(["Cancelled"], run.TextsOf("Message"));
            Assert.Equal("Connected", run.Find<Badge>("ConnectionState").Text);
            Assert.Empty(run.Rows);
        }

        void AssertRunning()
        {
            Assert.True(run.Reading.IsRunning);
            Assert.Single(run.Server.Requests);
        }
    }

    [AvaloniaFact(DisplayName = "TCP-24 a device that does not answer is reported with the timeout that was used, and TCP-21 its connection is closed")]
    public async Task ReportsTimeout()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "100");
        run.Server.StaySilent();

        await run.ClickAndTimeOutAsync("Read", 100);

        AssertFailed(run, "The device did not answer within 100 ms");
        await run.Server.WaitForDeparturesAsync(1, Token);
    }

    [AvaloniaFact(DisplayName = "TCP-25 a refused, a closed and a malformed answer have different messages, and TCP-27 the next read reconnects")]
    public async Task ReportsCauses()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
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
    }

    private static void AssertFailed(ScreenRun run, string message)
    {
        Assert.Equal([message], run.TextsOf("Message"));
        Assert.Equal("Reconnecting", run.Find<Badge>("ConnectionState").Text);
        Assert.Empty(run.Rows);
    }
}
