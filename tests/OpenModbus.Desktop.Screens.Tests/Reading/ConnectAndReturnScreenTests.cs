using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Reading;

public sealed class ConnectAndReturnScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "PROF-41 VAR-01 Connect replaces the list with the variables of that connection, with its name, address and state, and sends no request")]
    public async Task ShowsVariables()
    {
        using var run = new ScreenRun();
        Assert.False(run.ShowsVariables);
        run.OpenNew("Boiler");
        run.Type("Unit", "7");
        await run.SaveAsync();

        await run.ConnectStoredAsync();

        Assert.True(run.ShowsVariables);
        Assert.False(run.ShowsReadings);
        Assert.Equal(["Boiler"], run.TextsOf("ConnectionName"));
        Assert.Equal([$"{SimulatedServer.Host}:{run.Server.Port} · Unit ID 7"], run.TextsOf("Server"));
        Assert.Equal("Connected", State(run));
        Assert.Equal(1, run.Server.AcceptedConnections);
        Assert.Empty(run.Server.Requests);

        run.ShowReading();
        await run.ReadAsync();
        Assert.Equal((1, 7), (Assert.Single(run.Server.Requests).Connection, run.Server.Requests[0].Unit));
    }

    [AvaloniaFact(DisplayName = "PROF-42 a refused connection stays on the list and shows the name and the reason, and the next attempt works")]
    public async Task ShowsRefusal()
    {
        using var run = new ScreenRun();
        using var port = new RefusingPort();
        run.OpenNew("Boiler");
        run.Type("Port", $"{port.Number}");
        await run.SaveAsync();

        await run.ConnectStoredAsync();

        Assert.False(run.ShowsVariables);
        Assert.Equal(["\"Boiler\" was not connected. The server refused the connection."], run.TextsOf("Message"));

        run.OpenEdit("Boiler");
        run.Type("Port", $"{run.Server.Port}");
        await run.SaveAsync();
        await run.ConnectStoredAsync();
        Assert.True(run.ShowsVariables);
    }

    [AvaloniaFact(DisplayName = "PROF-43 Connections warns with the name while connected, and Cancel changes nothing")]
    public async Task CancelStays()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Type("Quantity", "3");
        await run.ReadAsync();

        run.Click("Back");
        Assert.Contains("\"Boiler\" will be disconnected.", run.TextsIn("Question"));
        Assert.Equal("Disconnect", run.Find<ContentControl>("AnswerConfirm").Content);
        Assert.True(run.Find<Control>("AnswerCancel").IsFocused);
        await run.AnswerAsync("AnswerCancel");

        Assert.True(run.ShowsReadings);
        Assert.False(run.IsAsking);
        Assert.True(run.Find<Control>("Back").IsFocused);
        Assert.Equal(3, run.Rows.Count);
        Assert.Equal("Connected", State(run));
        await run.ReadAsync();
        Assert.Equal(1, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "PROF-43 Disconnect closes the connection and shows the list")]
    public async Task DisconnectReturns()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        await run.ReadAsync();

        await run.LeaveAsync();

        Assert.False(run.ShowsReadings);
        Assert.False(run.IsAsking);
        await run.Server.WaitForDeparturesAsync(1, Token);
    }

    [AvaloniaFact(DisplayName = "PROF-43 Disconnect during a read stops it, closes the connection and shows the list")]
    public async Task DisconnectStopsRead()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.Server.StaySilent();
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);

        run.Click("Back");
        Assert.Contains("\"Boiler\" will be disconnected.", run.TextsIn("Question"));
        Assert.True(run.Reading.IsRunning);
        await run.AnswerAsync("AnswerConfirm");

        Assert.False(run.ShowsReadings);
        Assert.False(run.Reading.IsRunning);
        await run.Server.WaitForDeparturesAsync(1, Token);
    }

    [AvaloniaFact(DisplayName = "ALERT-49 the way back to the list does not wait for the answer of a cancelled read")]
    public async Task LeavesCancelledRead()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.Server.StaySilent();
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);
        run.Click("Cancel");
        await run.Reading.ReadCommand.ExecutionTask!;

        await run.LeaveAsync();

        Assert.False(run.ShowsReadings);
        await run.Server.WaitForDeparturesAsync(1, Token);
    }

    [AvaloniaFact(DisplayName = "PROF-43 a read that ends while the warning is open changes neither answer")]
    public async Task ReadEndsDuringWarning()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        var reply = new TaskCompletionSource<SimulatedReply>();
        run.Server.Behavior = _ => reply.Task;
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, Token);
        run.Click("Back");

        reply.SetResult(new SimulatedReply.Close());
        await run.Reading.ReadCommand.ExecutionTask!;
        Assert.True(run.IsAsking);
        await run.AnswerAsync("AnswerConfirm");

        Assert.False(run.ShowsReadings);
    }

    [AvaloniaFact(DisplayName = "PROF-46 Connections asks nothing after the connection was lost")]
    public async Task ReturnsAtOnce()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());
        await run.ReadAsync();
        Assert.Equal("Reconnecting", State(run));

        run.Click("Back");

        Assert.False(run.IsAsking);
        Assert.False(run.ShowsReadings);
    }

    [AvaloniaFact(DisplayName = "PROF-09 the readings open with the initial values and nothing of the previous connection")]
    public async Task StartsOver()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Choose("Area", 0);
        run.Choose("Base", 1);
        run.Type("Address", "3");
        run.Type("Quantity", "4");
        await run.ReadAsync();
        Assert.Equal(4, run.Rows.Count);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        run.ShowReading();
        AssertInitial(run);

        run.Type("Address", "5000");
        await run.ReadAsync();
        Assert.Single(run.TextsOf("Message"));
        run.Type("Quantity", "0");
        await run.ReadAsync();
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        run.ShowReading();
        AssertInitial(run);
    }

    [AvaloniaFact(DisplayName = "PROF-10 while a connection opens the screen says so, Cancel stops it and every other action is disabled")]
    public async Task WaitsForConnection()
    {
        using var run = new ScreenRun();
        run.OpenNew("Boiler");
        await run.SaveAsync();
        run.Connector.Opening = new TaskCompletionSource().Task;
        run.Click("Connect");

        Assert.Equal(["Waiting for the device…"], run.TextsOf("Running"));
        Assert.All(["Connect", "NewConnection", "Settings", "Import", "ExportAll"], name => Assert.False(run.Find<Control>(name).IsEffectivelyEnabled, name));
        Assert.Empty(run.EnabledActions("Boiler"));

        run.Click("Cancel");
        await run.ViewModel.ConnectCommand.ExecutionTask!;
        Assert.False(run.ShowsVariables);
        Assert.Equal(["Cancelled"], run.TextsOf("Message"));
        Assert.True(run.Find<Control>("Connect").IsEffectivelyEnabled);
    }

    private static void AssertInitial(ScreenRun run)
    {
        Assert.Equal((2, 0), (run.Find<ComboBox>("Area").SelectedIndex, run.Find<ComboBox>("Base").SelectedIndex));
        Assert.Equal(["0", "10"], new[] { "Address", "Quantity" }.Select(field => run.Find<TextBox>(field).Text));
        Assert.Null(run.ErrorOf("Quantity"));
        Assert.Empty(run.Rows);
        Assert.Empty(run.TextsOf("Message"));
        Assert.Equal(["Nothing was read yet"], run.TextsOf("NothingRead"));
        Assert.Equal("Connected", State(run));
    }

    private static string? State(ScreenRun run) => run.Find<Badge>("ConnectionState").Text;
}
