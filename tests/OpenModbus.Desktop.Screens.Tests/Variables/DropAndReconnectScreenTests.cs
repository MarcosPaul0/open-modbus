using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class DropAndReconnectScreenTests
{
    private const string Timeout = "The connection dropped while \"Level\" was being read. The device did not answer within 60000 ms.";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "VAR-45 an exception is shown on its variable, and the others and the connection go on")]
    public async Task IsolatesException()
    {
        using var run = await OpenAsync("Bad", "9000");
        await run.CreateVariableAsync("Level", "7");
        await run.Time.NextCycleAsync(Token);

        await run.UntilValueAsync("Level", "7");
        await run.UntilAsync(() => run.StateOf("Bad") == "Exception 02: Illegal data address");
        Assert.Null(run.ValueOf("Bad"));
        Assert.Equal("Connected", State(run));
        Assert.False(run.IsShown("DropNotice"));
        Assert.Equal(1, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "VAR-47 VAR-48 a drop keeps the last value as out of date and says why, and Reconnect resumes the observation")]
    public async Task DropsAndReconnects()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        await DropByTimeoutAsync(run);

        Assert.Equal(("7", "Out of date", "Reconnecting"), (run.ValueOf("Level"), run.StateOf("Level"), State(run)));
        Assert.Equal([Timeout], run.TextsOf("DropReason"));
        run.ShowReading();
        Assert.Equal([Timeout], run.TextsOf("DropReason"));
        run.ShowVariables();
        var requests = run.Server.Requests.Count;

        var answer = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => answer.Task;
        await run.ReconnectAsync();
        await run.Server.WaitForRequestsAsync(requests + 1, Token);
        Assert.Equal(("7", "Out of date", "Connected"), (run.ValueOf("Level"), run.StateOf("Level"), State(run)));
        Assert.False(run.IsShown("DropNotice"));

        answer.SetResult(new SimulatedReply.Raw(3, 2, 0, 9));
        await run.UntilValueAsync("Level", "9");
        Assert.Null(run.StateOf("Level"));
    }

    [AvaloniaFact(DisplayName = "VAR-49 LIVE-05 a reconnection that fails says why, and keeps the values and the offer")]
    public async Task ReconnectionFails()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        await DropByTimeoutAsync(run);
        run.Server.Dispose();

        await run.ReconnectAsync();

        Assert.Equal([Timeout], run.TextsOf("DropReason"));
        Assert.Equal(["Could not reconnect. The server refused the connection. Attempt 2 in 2 s"], run.TextsOf("ReconnectProgress"));
        Assert.Equal(("7", "Out of date"), (run.ValueOf("Level"), run.StateOf("Level")));
        Assert.True(run.Find<Control>("Reconnect").IsEffectivelyEnabled);
    }

    [AvaloniaFact(DisplayName = "VAR-48 a one-off reading that opens the connection again also resumes the observation")]
    public async Task ReadingReconnects()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        await DropByTimeoutAsync(run);
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());

        run.ShowReading();
        await run.ReadAsync();

        run.ShowVariables();
        await run.UntilAsync(() => run.StateOf("Level") is null);
        Assert.Equal("7", run.ValueOf("Level"));
        Assert.False(run.IsShown("DropNotice"));
    }

    [AvaloniaFact(DisplayName = "VAR-47 a one-off reading that closes the connection says why only once on its own screen, and the variables say it too")]
    public async Task ReadingDrops()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        run.ShowReading();
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());

        await run.ReadAsync();

        Assert.Equal(["The server closed the connection"], run.TextsOf("Message"));
        Assert.Empty(run.TextsOf("DropReason"));
        Assert.True(run.IsShown("Reconnect"));
        run.ShowVariables();
        Assert.Equal(["The connection was closed. The server closed the connection."], run.TextsOf("DropReason"));
        Assert.Equal("Out of date", run.StateOf("Level"));
    }

    [AvaloniaFact(DisplayName = "LIVE-06 LIVE-08 nothing on screen stops a reconnection without an answer, and the way back to the list ends it")]
    public async Task LeavesReconnection()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        await DropByTimeoutAsync(run);
        run.Connector.Opening = new TaskCompletionSource().Task;

        run.Pick("Reconnect");
        await run.UntilAsync(() => run.TextsOf("ReconnectProgress") is ["Attempt 1: waiting for the server…"]);
        Assert.Equal([Timeout], run.TextsOf("DropReason"));
        Assert.False(run.Find<Control>("Reconnect").IsEffectivelyEnabled);
        Assert.Single(run.Find<Control>("DropNotice").GetVisualDescendants().OfType<Avalonia.Controls.Button>());

        run.Pick("Back");
        await run.OpenConnection.BackCommand.ExecutionTask!;
        Assert.False(run.IsAsking);
        Assert.Equal(["Boiler"], run.Connections);
        var accepted = run.Server.AcceptedConnections;
        run.Connector.Opening = Task.CompletedTask;
        run.Time.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(accepted, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "LIVE-01 LIVE-04 LIVE-09 the connection comes back without the user, who sees the attempt and the seconds left")]
    public async Task ReconnectsAlone()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        await DropByTimeoutAsync(run);
        await run.UntilAsync(() => run.TextsOf("ReconnectProgress") is ["Attempt 1 in 1 s"]);
        Assert.Equal("Reconnecting", State(run));
        run.Server.Set(3, 7, 9);
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());

        await run.Time.NextCycleAsync(Token);

        await run.UntilValueAsync("Level", "9");
        await run.UntilAsync(() => State(run) == "Connected");
        Assert.Null(run.StateOf("Level"));
        Assert.False(run.IsShown("DropNotice"));
    }

    [AvaloniaFact(DisplayName = "BACK-60 BACK-61 BACK-62 LIVE-16 after 20 attempts that fail the next ones go on, with their number and no total, the old value and the offer to try now")]
    public async Task GoesOnAfterTwenty()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        await DropByTimeoutAsync(run);
        run.Server.Dispose();
        for (var attempt = 1; attempt <= 20; attempt++)
        {
            await run.ReconnectAsync();
        }

        Assert.Equal("Reconnecting", State(run));
        Assert.Equal([Timeout], run.TextsOf("DropReason"));
        Assert.Equal(["Could not reconnect. The server refused the connection. Attempt 21 in 30 s"], run.TextsOf("ReconnectProgress"));
        Assert.Equal(("7", "Out of date"), (run.ValueOf("Level"), run.StateOf("Level")));

        await run.ReconnectAsync();
        Assert.Equal("Reconnecting", State(run));
        Assert.Equal(["Could not reconnect. The server refused the connection. Attempt 22 in 30 s"], run.TextsOf("ReconnectProgress"));
    }

    [AvaloniaFact(DisplayName = "LIVE-10 while an attempt has no answer the user switches screens and creates a variable")]
    public async Task StaysResponsiveWhileReconnecting()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        await DropByTimeoutAsync(run);
        run.Connector.Opening = new TaskCompletionSource().Task;
        run.Pick("Reconnect");

        run.ShowReading();
        Assert.True(run.ShowsReadings);
        run.ShowVariables();
        await run.CreateVariableAsync("Pump", "3");

        Assert.Equal(["Level", "Pump"], run.TextsOf("VariableName"));
        Assert.Equal("Reconnecting", State(run));
    }

    [AvaloniaFact(DisplayName = "LIVE-11 while nothing is observed a server that closed is noticed by the next read")]
    public async Task NoticesAtNextRead()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());
        run.Time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal("Connected", State(run));

        await run.ReadAsync();

        Assert.Equal("Reconnecting", State(run));
    }

    [AvaloniaFact(DisplayName = "VAR-50 VAR-41 while a request has no answer the user goes on creating a variable")]
    public async Task StaysResponsive()
    {
        using var run = await OpenAsync("Level", "7", isSilent: true);
        await run.Server.WaitForRequestsAsync(1, Token);

        await run.CreateVariableAsync("Pump", "3");

        Assert.Equal(["Level", "Pump"], run.TextsOf("VariableName"));
        Assert.Single(run.Server.Requests);
        Assert.Equal("Connected", State(run));
    }

    private static string? State(ScreenRun run) => run.Find<Badge>("ConnectionState").Text;

    private static async Task<ScreenRun> OpenAsync(string variable, string address, bool isSilent = false)
    {
        var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        if (isSilent)
        {
            run.Server.StaySilent();
        }

        await run.CreateVariableAsync(variable, address);
        return run;
    }

    /// <summary>Lets the next request of the observation pass its timeout.</summary>
    private static async Task DropByTimeoutAsync(ScreenRun run)
    {
        var before = run.Server.Requests.Count;
        run.Server.StaySilent();
        await run.Time.NextCycleAsync(Token);
        await run.Server.WaitForRequestsAsync(before + 1, Token);
        run.Time.Advance(TimeSpan.FromSeconds(60));
        await run.UntilAsync(() => run.TextsOf("DropReason") is [not null]);
    }
}
