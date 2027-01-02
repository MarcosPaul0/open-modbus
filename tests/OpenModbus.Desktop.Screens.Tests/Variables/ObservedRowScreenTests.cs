using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class ObservedRowScreenTests
{
    [AvaloniaTheory(DisplayName = "PLAN-60 PLAN-62 a row saved from Observe says that it is observed, and a click on it leads to its variable, which stands out")]
    [InlineData("en-US", "Already observed: \"Level\". Click to see it")]
    [InlineData("pt-BR", "Já observado: \"Level\". Clique para ver")]
    public async Task LeadsToVariable(string language, string hint)
    {
        using var run = await ReadAsync(language);
        await run.StoreElsewhereAsync("Pump", "30");
        Assert.False(run.IsRowObserved(1));
        run.ClickObserve(1);
        run.Type("VariableEditName", "Level");
        await run.SaveVariableAsync();

        Assert.True(run.ShowsReadings);
        Assert.Equal([false, true, false], Enumerable.Range(0, 3).Select(run.IsRowObserved));
        Assert.Equal((hint, hint), (ToolTip.GetTip(run.ObserveButtons[1]), AutomationProperties.GetName(run.ObserveButtons[1])));
        Assert.True(run.ObserveButtons[1].IsFocused);
        run.ClickObserve(1);

        Assert.False(run.IsEditingVariable);
        Assert.True(run.ShowsVariables);
        Assert.Equal(["Level", "Pump"], run.TextsOf("VariableName"));
        Assert.Equal(["Level"], run.Highlighted);
        Assert.Empty(run.TextsOf("VariablesMessage"));
        Assert.True(run.InVariable<Control>("Level", "VariableActions").IsFocused);
    }

    [AvaloniaFact(DisplayName = "PLAN-62 a variable stops standing out when the user leaves the list, and another row makes only its own stand out")]
    public async Task ForgetsHighlight()
    {
        using var run = await ReadAsync();
        await run.StoreElsewhereAsync("First", "20");
        await run.StoreElsewhereAsync("Last", "22");
        run.ShowReading();
        run.ClickObserve(0);
        Assert.Equal(["First"], run.Highlighted);

        run.ShowReading();
        run.ShowVariables();
        Assert.Empty(run.Highlighted);

        run.ShowReading();
        run.ClickObserve(2);
        Assert.Equal(["Last"], run.Highlighted);
    }

    [AvaloniaFact(DisplayName = "PLAN-62 a click on the variable keeps it standing out, and a click anywhere else ends that, even where nothing takes the focus")]
    public async Task EndsWithClickElsewhere()
    {
        using var run = await ReadAsync();
        await run.StoreElsewhereAsync("First", "20");
        await run.StoreElsewhereAsync("Last", "22");
        foreach (var elsewhere in new Func<Control>[] { () => run.InVariable<Control>("Last", "VariableName"), () => run.Find<ScrollViewer>("VariablesScroll") })
        {
            run.ShowReading();
            run.ClickObserve(0);
            run.Click(run.InVariable<Control>("First", "VariableName"));
            Assert.Equal(["First"], run.Highlighted);

            run.Click(elsewhere());

            Assert.Empty(run.Highlighted);
            Assert.True(run.ShowsVariables);
        }
    }

    [AvaloniaFact(DisplayName = "PLAN-62 the click that ends the highlight still does what it is for")]
    public async Task KeepsClickElsewhere()
    {
        using var run = await ReadAsync();
        await run.StoreElsewhereAsync("First", "20");
        await run.StoreElsewhereAsync("Last", "22");
        run.ShowReading();
        run.ClickObserve(0);

        await run.ToggleObservedAsync("Last");

        Assert.Empty(run.Highlighted);
        Assert.False(run.Stored[0].Variables.Single(variable => variable.Name.Value == "Last").IsObserved);
    }

    [AvaloniaFact(DisplayName = "PLAN-62 the keyboard keeps the variable standing out inside its row and its menu, and ends that when it leaves the row")]
    public async Task EndsWithFocusElsewhere()
    {
        using var run = await ReadAsync();
        await run.StoreElsewhereAsync("First", "20");
        await run.StoreElsewhereAsync("Last", "22");
        run.ShowReading();
        run.ClickObserve(0);

        Press(PhysicalKey.Enter);
        Press(PhysicalKey.ArrowDown);
        Assert.Equal(["First"], run.Highlighted);
        Press(PhysicalKey.Escape);
        foreach (var control in new[] { "VariablePause", "VariableObserved" })
        {
            Press(PhysicalKey.Tab, RawInputModifiers.Shift);
            Assert.True(run.InVariable<Control>("First", control).IsFocused);
            Assert.Equal(["First"], run.Highlighted);
        }

        Press(PhysicalKey.Tab);
        Press(PhysicalKey.Tab);
        Press(PhysicalKey.Tab);
        Assert.True(run.InVariable<Control>("Last", "VariableObserved").IsFocused);
        Assert.Empty(run.Highlighted);

        void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            run.Window.KeyPressQwerty(key, modifiers);
            run.Window.KeyReleaseQwerty(key, modifiers);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact(DisplayName = "PLAN-60 every row that a value takes says so, a new read too, and it offers Observe again when nothing observes it")]
    public async Task FollowsVariables()
    {
        using var run = await ReadAsync();
        run.ClickObserve(1);
        run.Type("VariableEditName", "Total");
        run.ChooseInterpretation("Unsigned integer, 32 bits");
        await run.SaveVariableAsync();
        Assert.Equal([false, true, true], Enumerable.Range(0, 3).Select(run.IsRowObserved));
        await run.ReadAsync();
        Assert.Equal([false, true, true], Enumerable.Range(0, 3).Select(run.IsRowObserved));

        run.ClickObserve(2);
        Assert.Equal(["Total"], run.Highlighted);
        await run.ToggleObservedAsync("Total");
        run.ShowReading();

        Assert.Equal([false, false, false], Enumerable.Range(0, 3).Select(run.IsRowObserved));
        Assert.Equal("Observe", ToolTip.GetTip(run.ObserveButtons[1]));
        run.ClickObserve(1);
        Assert.True(run.IsEditingVariable);
    }

    [AvaloniaFact(DisplayName = "PLAN-60 an address of another type of data is not observed")]
    public async Task SeparatesAreas()
    {
        using var run = await ReadAsync();
        await run.StoreElsewhereAsync("Level", "21");
        run.ShowReading();
        Assert.True(run.IsRowObserved(1));

        run.Choose(Domain.Variables.ModbusArea.Coils);
        await run.ReadAsync();

        Assert.Equal([false, false, false], Enumerable.Range(0, 3).Select(run.IsRowObserved));
    }

    [AvaloniaFact(DisplayName = "PLAN-62 the variable is brought into sight in a long list, also with the keyboard")]
    public async Task ScrollsToVariable()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        await run.StoreVariablesAsync(Enumerable.Range(1, 100).Select(number => $"Sensor {number:000}"));
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        run.ShowReading();
        run.Type("Address", "90");
        run.Type("Quantity", "1");
        await run.ReadAsync();

        run.ObserveButtons[0].Focus();
        run.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["Sensor 090"], run.Highlighted);
        var scroll = run.Find<ScrollViewer>("VariablesScroll");
        var name = run.InVariableAsItIs("Sensor 090", "VariableName");
        Assert.InRange(name.TranslatePoint(default, scroll)!.Value.Y, 0, scroll.Bounds.Height - name.Bounds.Height);
    }

    [AvaloniaTheory(DisplayName = "PLAN-61 a variable equal to another one is refused next to the address with the name of that one, and nothing is stored")]
    [InlineData("en-US", "\"Level\" already reads this address in the same way")]
    [InlineData("pt-BR", "\"Level\" já lê este endereço da mesma forma")]
    public async Task RefusesEqualVariable(string language, string reason)
    {
        using var run = await ReadAsync(language);
        await run.StoreElsewhereAsync("Level", "21");
        run.ShowVariables();
        run.OpenNewVariable("Again", "21");

        await run.SaveVariableAsync();

        Assert.True(run.IsEditingVariable);
        Assert.Equal(reason, run.ErrorOf("VariableEditAddress"));
        Assert.Single(run.Stored[0].Variables);
        run.Type("VariableEditAddress", "22");
        Assert.Null(run.ErrorOf("VariableEditAddress"));
        await run.SaveVariableAsync();
        Assert.Equal(2, run.Stored[0].Variables.Count);
    }

    private static async Task<ScreenRun> ReadAsync(string language = "en-US")
    {
        var run = new ScreenRun(language);
        await run.ConnectAsync(timeout: "60000");
        run.Type("Address", "20");
        run.Type("Quantity", "3");
        await run.ReadAsync();
        return run;
    }
}
