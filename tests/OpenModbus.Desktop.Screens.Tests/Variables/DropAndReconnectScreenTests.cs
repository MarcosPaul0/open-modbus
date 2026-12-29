using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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

        Assert.Equal(("7", "Out of date", "Disconnected"), (run.ValueOf("Level"), run.StateOf("Level"), State(run)));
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

    [AvaloniaFact(DisplayName = "VAR-49 a reconnection that fails says why, and keeps the values and the offer")]
    public async Task ReconnectionFails()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        await DropByTimeoutAsync(run);
        run.Server.Dispose();

        await run.ReconnectAsync();

        Assert.Equal(["Could not reconnect. The server refused the connection."], run.TextsOf("DropReason"));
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

    [AvaloniaFact(DisplayName = "VAR-49 VAR-50 a reconnection without an answer can be cancelled, or left behind with the way back to the list")]
    public async Task CancelsReconnection()
    {
        using var run = await OpenAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        await DropByTimeoutAsync(run);
        run.Connector.Opening = new TaskCompletionSource().Task;

        run.Pick("Reconnect");
        Assert.Equal(["Waiting for the device…"], run.TextsOf("DropReason"));
        Assert.False(run.Find<Control>("Reconnect").IsEffectivelyEnabled);
        run.Pick("CancelReconnect");
        await run.OpenConnection.ReconnectCommand.ExecutionTask!;
        Assert.Equal(["Could not reconnect. Cancelled."], run.TextsOf("DropReason"));

        run.Pick("Reconnect");
        run.Pick("Back");
        await run.OpenConnection.BackCommand.ExecutionTask!;
        Assert.False(run.IsAsking);
        Assert.Equal(["Boiler"], run.Connections);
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
