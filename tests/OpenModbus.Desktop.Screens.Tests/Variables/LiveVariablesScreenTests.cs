using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class LiveVariablesScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "VAR-04 without variables the screen says what one is for, and offers a new one and the one-off reading")]
    public async Task ExplainsEmptyScreen()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.ShowVariables();

        var texts = run.TextsIn("NoVariable");
        Assert.Contains("Nothing is being observed yet", texts);
        Assert.Contains("A variable gives a name to an address of the device and shows its value here, updated every second.", texts);
        Assert.True(run.Find<Control>("NewVariable").IsEffectivelyEnabled);

        run.Pick("PickFromReading");
        Assert.True(run.ShowsReadings);
    }

    [AvaloniaFact(DisplayName = "VAR-10 a new variable starts as holding register 0 in base 0, observed, with no name and no description")]
    public async Task OpensWithInitialValues()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.ShowVariables();

        run.Pick("NewVariable");

        Assert.Equal(["", "", "0"], new[] { "VariableEditName", "VariableEditDescription", "VariableEditAddress" }.Select(name => run.Find<TextBox>(name).Text));
        Assert.Equal((2, 0), (run.Find<ComboBox>("VariableEditArea").SelectedIndex, run.Find<ComboBox>("VariableEditBase").SelectedIndex));
        Assert.True(run.Find<CheckBox>("VariableEditObserved").IsChecked);
        Assert.True(run.Find<Control>("VariableEditName").IsFocused);
    }

    [AvaloniaFact(DisplayName = "VAR-20 VAR-03 VAR-40 a saved variable appears in the table and its value changes by itself every second")]
    public async Task ShowsLiveValue()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(unit: "7", timeout: "60000");
        run.ShowVariables();
        ushort level = 41;
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Raw([3, 2, 0, (byte)level]));

        run.OpenNewVariable("Level", "100");
        run.Type("VariableEditDescription", "Tank 2");
        await run.SaveVariableAsync();

        Assert.False(run.IsEditingVariable);
        Assert.Equal(["Variable saved"], run.TextsOf("VariablesMessage"));
        Assert.Equal(
            ["Level", "Tank 2", "100", "Holding registers (FC03)", "uint16"],
            new[] { "VariableName", "VariableDescription", "VariableAddress", "VariableArea", "VariableInterpretation" }.Select(name => run.TextOf("Level", name)));
        await run.UntilValueAsync("Level", "41");
        Assert.Null(run.StateOf("Level"));

        level = 42;
        await run.Time.NextCycleAsync(Token);
        await run.UntilValueAsync("Level", "42");
        Assert.All(run.Server.Requests, request => Assert.Equal((7, 3, 100, 1), (request.Unit, request.Function, request.Address, request.Quantity)));
    }

    [AvaloniaFact(DisplayName = "VAR-03 the variables are listed by name, ignoring case")]
    public async Task ListsByName()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        foreach (var (index, name) in new[] { "pump", "Álcool", "Mill", "boiler" }.Index())
        {
            run.OpenNewVariable(name, $"{5 + index}");
            await run.SaveVariableAsync();
        }

        Assert.Equal(["boiler", "Mill", "pump", "Álcool"], run.TextsOf("VariableName"));
    }

    [AvaloniaFact(DisplayName = "VAR-02 VAR-41 switching screens keeps the connection and the one-off reading as it was, and the observation goes on")]
    public async Task SwitchesScreens()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.Type("Address", "20");
        run.Type("Quantity", "3");
        await run.ReadAsync();
        run.ShowVariables();
        run.OpenNewVariable("Level", "7");
        await run.SaveVariableAsync();
        await run.UntilValueAsync("Level", "7");

        run.ShowReading();
        Assert.Equal(["20", "3"], new[] { "Address", "Quantity" }.Select(name => run.Find<TextBox>(name).Text));
        Assert.Equal([20, 21, 22], run.Rows.Select(row => row.Address));
        var before = run.Server.Requests.Count;
        await run.Time.NextCycleAsync(Token);
        await run.Server.WaitForRequestsAsync(before + 1, Token);

        run.ShowVariables();
        run.Pick("NewVariable");
        await run.Time.NextCycleAsync(Token);
        await run.Server.WaitForRequestsAsync(before + 2, Token);
        Assert.Equal(1, run.Server.AcceptedConnections);
        Assert.Equal(0, run.Server.OverlappingRequests);
    }

    [AvaloniaFact(DisplayName = "VAR-44 a connection opened afterwards shows only its own variables and values, and VAR-60 the first one still has its own")]
    public async Task SeparatesConnections()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler", "Pump");
        await run.ConnectStoredAsync("Boiler");
        run.OpenNewVariable("Level", "7");
        await run.SaveVariableAsync();
        await run.UntilValueAsync("Level", "7");
        await run.LeaveAsync();
        var before = run.Server.Requests.Count;

        await run.ConnectStoredAsync("Pump");
        Assert.Empty(run.TextsOf("VariableName"));
        Assert.Equal(before, run.Server.Requests.Count);
        await run.LeaveAsync();

        run.Server.StaySilent();
        await run.ConnectStoredAsync("Boiler");
        Assert.Equal(["Level"], run.TextsOf("VariableName"));
        Assert.Null(run.ValueOf("Level"));
        Assert.Equal("Waiting for the first value…", run.StateOf("Level"));
    }

    [AvaloniaFact(DisplayName = "VAR-60 the variables are there when the application opens again, and are observed after connecting")]
    public async Task RestoresVariables()
    {
        using var folder = new TemporaryFolder();
        int port;
        using (var first = new ScreenRun(folder: folder))
        {
            port = first.Server.Port;
            await first.ConnectAsync();
            first.ShowVariables();
            first.OpenNewVariable("Level", "7");
            await first.SaveVariableAsync();
        }

        using var run = new ScreenRun(folder: folder);
        run.OpenEdit("Boiler");
        run.Type("Port", $"{run.Server.Port}");
        await run.SaveAsync();
        await run.ConnectStoredAsync();

        Assert.Equal(["Level"], run.TextsOf("VariableName"));
        await run.UntilValueAsync("Level", "7");
    }
}
