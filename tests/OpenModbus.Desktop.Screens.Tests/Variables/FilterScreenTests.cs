using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Application.Reading;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class FilterScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaTheory(DisplayName = "LIVE-40 LIVE-42 LIVE-69 the search hides the other variables, tells how many are shown, explains an empty list and offers to clear the filter")]
    [InlineData("en-US", "1 of 3", "0 of 3", "No variable to show", "Clear filter")]
    [InlineData("pt-BR", "1 de 3", "0 de 3", "Nenhuma variável para mostrar", "Limpar filtro")]
    public async Task Searches(string language, string one, string none, string title, string clear)
    {
        using var run = await OpenAsync(language, "Nível", "Pump", "Valve");
        Assert.False(run.IsShown("VariablesShown"));

        run.Type("VariableSearch", " nivel");
        Assert.Equal(["Nível"], run.TextsOf("VariableName"));
        Assert.Equal([one], run.TextsOf("VariablesShown"));
        Assert.False(run.IsShown("NoMatch"));

        run.Type("VariableSearch", "tank");
        Assert.Equal([none], run.TextsOf("VariablesShown"));
        Assert.Equal([title], run.TextsOf("NoMatchTitle"));
        Assert.False(run.IsShown("NoVariable"));
        Assert.Equal(clear, run.Find<Button>("ClearFilter").Content);

        run.Click("ClearFilter");
        Assert.Equal(["Nível", "Pump", "Valve"], run.TextsOf("VariableName"));
        Assert.Equal("", run.Find<TextBox>("VariableSearch").Text);
        Assert.True(run.Find<TextBox>("VariableSearch").IsFocused);
        Assert.False(run.IsShown("VariablesShown"));
    }

    [AvaloniaFact(DisplayName = "LIVE-41 the selected state follows what the user and the device do, and Clear filter goes back to all")]
    public async Task FollowsState()
    {
        using var run = await OpenAsync("en-US", "Level", "Pump");
        Choose(run, VariableState.Paused);
        Assert.True(run.IsShown("NoMatch"));
        run.Pick("PauseAll");
        Assert.Equal(["Level", "Pump"], run.TextsOf("VariableName"));
        run.Click(run.InVariable<Button>("Pump", "VariablePause"));
        Assert.Equal(["Level"], run.TextsOf("VariableName"));

        Choose(run, VariableState.WithProblem);
        await run.UntilAsync(() => run.IsShown("NoMatch"));
        run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());
        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => run.TextsOf("VariableName") is ["Pump"]);

        run.Type("VariableSearch", "level");
        run.Click("ClearFilter");
        Assert.Equal((0, ""), (run.Find<ComboBox>("VariableStateFilter").SelectedIndex, run.Find<TextBox>("VariableSearch").Text));
        Assert.Equal(["Level", "Pump"], run.TextsOf("VariableName"));
    }

    [AvaloniaFact(DisplayName = "LIVE-41 a variable that the user stops observing leaves the list of the observed ones, and the change is stored")]
    public async Task StoresChangeOfHiddenRow()
    {
        using var run = await OpenAsync("en-US", "Level", "Pump");
        Choose(run, VariableState.Observed);

        await run.ToggleObservedAsync("Level");

        Assert.Equal(["Pump"], run.TextsOf("VariableName"));
        Assert.Equal([false, true], run.Stored[0].Variables.Select(variable => variable.IsObserved));
        Choose(run, VariableState.All);
        Assert.Equal("Not observed", run.StateOf("Level"));
    }

    [AvaloniaTheory(DisplayName = "LIVE-43 LIVE-44 LIVE-69 a click on a header sorts by it, another inverts the order, and the header tells which one is in use")]
    [InlineData("en-US", "Name", "Address", "ascending order", "descending order")]
    [InlineData("pt-BR", "Nome", "Endereço", "ordem crescente", "ordem decrescente")]
    public async Task Sorts(string language, string name, string address, string ascending, string descending)
    {
        using var run = await OpenAsync(language, "Pump", "Level", "Valve");
        ShowsOrder(["Level", "Pump", "Valve"], ($"{name} ↑", $"{name}, {ascending}"), (address, address));

        run.Click("SortByName");
        ShowsOrder(["Valve", "Pump", "Level"], ($"{name} ↓", $"{name}, {descending}"), (address, address));

        run.Click("SortByAddress");
        ShowsOrder(["Pump", "Level", "Valve"], (name, name), ($"{address} ↑", $"{address}, {ascending}"));

        run.Click("SortByAddress");
        ShowsOrder(["Valve", "Level", "Pump"], (name, name), ($"{address} ↓", $"{address}, {descending}"));

        run.Click("SortByName");
        ShowsOrder(["Level", "Pump", "Valve"], ($"{name} ↑", $"{name}, {ascending}"), (address, address));

        void ShowsOrder(string[] names, (string, string) byName, (string, string) byAddress)
        {
            Assert.Equal(names, run.TextsOf("VariableName"));
            Assert.Equal((byName, byAddress), (HeaderOf("SortByName"), HeaderOf("SortByAddress")));
        }

        (string?, string?) HeaderOf(string button) =>
            (run.Find<Button>(button).Content as string, AutomationProperties.GetName(run.Find<Button>(button)));
    }

    [AvaloniaFact(DisplayName = "LIVE-45 the filter and the order stay after a visit to the one-off reading, and a connection opened from the list starts without them")]
    public async Task KeepsWhileOpen()
    {
        using var run = await OpenAsync("en-US", "Pump", "Level", "Pipe");
        run.Type("VariableSearch", "p");
        Choose(run, VariableState.Observed);
        run.Click("SortByAddress");
        Assert.Equal(["Pump", "Pipe"], run.TextsOf("VariableName"));

        run.ShowReading();
        run.ShowVariables();
        Assert.Equal(["Pump", "Pipe"], run.TextsOf("VariableName"));
        Assert.Equal(("p", 1, "Address ↑"), Shown());

        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        run.ShowVariables();
        Assert.Equal(["Level", "Pipe", "Pump"], run.TextsOf("VariableName"));
        Assert.Equal(("", 0, "Address"), Shown());

        (string?, int, string?) Shown() => (
            run.Find<TextBox>("VariableSearch").Text ?? "",
            run.Find<ComboBox>("VariableStateFilter").SelectedIndex,
            run.Find<Button>("SortByAddress").Content as string);
    }

    [AvaloniaFact(DisplayName = "LIVE-46 a filter and an order change no request, also of the variables that they hide")]
    public async Task ReadsTheSame()
    {
        using var run = await OpenAsync("en-US", "Level", "Pump");
        var before = await CycleAsync();

        run.Type("VariableSearch", "tank");
        run.Click("SortByAddress");
        Assert.True(run.IsShown("NoMatch"));
        run.Server.Set(3, 1, 77);
        Assert.Equal(before, await CycleAsync());

        Assert.StartsWith("2 variables in 1 request", run.Variables.Summary, StringComparison.Ordinal);
        run.Click("ClearFilter");
        await run.UntilValueAsync("Level", "77");

        async Task<IReadOnlyList<SimulatedRequest>> CycleAsync()
        {
            var count = run.Server.Requests.Count;
            await run.Time.NextCycleAsync(Token);
            await run.Server.WaitForRequestsAsync(count + 1, Token);
            return [.. run.Server.Requests.Skip(count)];
        }
    }

    [AvaloniaFact(DisplayName = "LIVE-47 a click on Observed shows its variable, which stands out, even when the filter hid it, and keeps the filter when it did not")]
    public async Task ClearsForObserved()
    {
        using var run = await OpenAsync("en-US", "Level", "Pump");
        run.ShowReading();
        run.Type("Address", "1");
        run.Type("Quantity", "2");
        await run.ReadAsync();
        run.ShowVariables();
        run.Type("VariableSearch", "pump");

        run.ShowReading();
        run.ClickObserve(1);
        Assert.Equal(["Pump"], run.TextsOf("VariableName"));
        Assert.Equal(["Pump"], run.Highlighted);

        run.ShowReading();
        run.ClickObserve(0);
        Assert.Equal(["Level", "Pump"], run.TextsOf("VariableName"));
        Assert.Equal(["Level"], run.Highlighted);
        Assert.Equal("", run.Find<TextBox>("VariableSearch").Text);
    }

    [AvaloniaFact(DisplayName = "LIVE-40 LIVE-43 one of 500 variables is found by its address, and the last one comes first in the inverse order")]
    public async Task FindsInMany()
    {
        using var run = await OpenAsync("en-US", [.. Enumerable.Range(1, 500).Select(number => $"Sensor {number:000}")]);

        run.Type("VariableSearch", "437");
        Assert.Equal(["Sensor 437"], run.TextsOf("VariableName"));
        Assert.Equal(["1 of 500"], run.TextsOf("VariablesShown"));

        run.Type("VariableSearch", "");
        run.Click("SortByAddress");
        run.Click("SortByAddress");
        Assert.Equal("Sensor 500", run.TextsOf("VariableName")[0]);
    }

    private static void Choose(ScreenRun run, VariableState state) => run.Choose("VariableStateFilter", (int)state);

    /// <summary>Opens a connection with these variables, at the addresses 1, 2 and so on, and waits for the value of the first row.</summary>
    private static async Task<ScreenRun> OpenAsync(string language, params string[] names)
    {
        var run = new ScreenRun(language);
        await run.ConnectAsync();
        await run.StoreVariablesAsync(names);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        run.ShowVariables();
        await run.UntilAsync(() => names.Length > 10 || names.All(name => run.ValueOf(name) is not null));
        return run;
    }
}
