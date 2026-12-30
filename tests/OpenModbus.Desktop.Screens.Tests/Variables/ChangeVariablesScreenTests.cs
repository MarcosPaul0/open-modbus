using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class ChangeVariablesScreenTests
{
    private const string NotSaved = "Not saved. The file could not be opened.";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaTheory(DisplayName = "VAR-05 each of 500 variables can be reached while New variable stays visible")]
    [InlineData(1100, 700)]
    [InlineData(800, 600)]
    public async Task ListsMany(int width, int height)
    {
        using var run = await OpenAsync();
        var names = Enumerable.Range(1, 500).Select(number => $"Sensor {number:000}").ToList();
        await run.StoreVariablesAsync(names);
        await run.LeaveAsync();
        run.Server.StaySilent();
        await run.ConnectStoredAsync();
        (run.Window.Width, run.Window.Height) = (width, height);
        Dispatcher.UIThread.RunJobs();

        var scroll = run.Find<ScrollViewer>("VariablesScroll");
        HashSet<string?> reached = [.. Whole()];
        for (var before = -1.0; scroll.Offset.Y > before;)
        {
            before = scroll.Offset.Y;
            scroll.Offset += new Vector(0, 200);
            Dispatcher.UIThread.RunJobs();
            reached.UnionWith(Whole());
        }

        Assert.Equal(names, reached.Order());
        Assert.True(new Rect(0, 0, width, height).Contains(PlaceOf(run, run.Find<Control>("NewVariable"))));

        IEnumerable<string?> Whole()
        {
            var visible = PlaceOf(run, scroll);
            return run.TextsOf("VariableName").Where(name => visible.Contains(PlaceOf(run, run.InVariableAsItIs(name!, "VariableActions"))));
        }
    }

    [AvaloniaFact(DisplayName = "VAR-06 VAR-07 clearing Observed stops the reading and removes the value, marking it reads again, and both are stored")]
    public async Task Toggles()
    {
        using var folder = new TemporaryFolder();
        using var run = await OpenAsync(folder);
        await run.CreateVariableAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");

        await run.ToggleObservedAsync("Level");
        Assert.False(run.InVariable<CheckBox>("Level", "VariableObserved").IsChecked);
        Assert.Null(run.ValueOf("Level"));
        Assert.Equal("Not observed", run.StateOf("Level"));
        await run.LeaveAsync();
        var before = run.Server.Requests.Count;
        await run.ConnectStoredAsync();
        Assert.Equal("Not observed", run.StateOf("Level"));
        using (var again = new ScreenRun(folder: folder))
        {
            Assert.False(Assert.Single(Assert.Single(again.Stored).Variables).IsObserved);
        }

        // Only the reading of the user reaches the device.
        run.ShowReading();
        await run.ReadAsync();
        Assert.Equal(before + 1, run.Server.Requests.Count);
        run.ShowVariables();

        run.Server.StaySilent();
        await run.ToggleObservedAsync("Level");
        Assert.True(run.InVariable<CheckBox>("Level", "VariableObserved").IsChecked);
        Assert.Equal("Waiting for the first value…", run.StateOf("Level"));
        await run.Server.WaitForRequestsAsync(before + 2, Token);
        using var last = new ScreenRun(folder: folder);
        Assert.True(Assert.Single(Assert.Single(last.Stored).Variables).IsObserved);
    }

    [AvaloniaFact(DisplayName = "VAR-06 two quick clicks on Observed end in the last choice")]
    public async Task TogglesTwice()
    {
        using var run = await OpenAsync();
        await run.CreateVariableAsync("Level", "7");

        run.Click(run.InVariable<CheckBox>("Level", "VariableObserved"));
        run.Click(run.InVariable<CheckBox>("Level", "VariableObserved"));
        await run.SettleAsync();

        Assert.True(run.InVariable<CheckBox>("Level", "VariableObserved").IsChecked);
        Assert.True(Assert.Single(Assert.Single(run.Stored).Variables).IsObserved);
    }

    [AvaloniaFact(DisplayName = "VAR-11 VAR-15 Edit opens the modal with the stored values, with the address in the base of the variable")]
    public async Task Edits()
    {
        using var run = await OpenAsync();
        run.OpenNewVariable("Level", "101");
        run.Type("VariableEditDescription", "Tank 2");
        run.Choose("VariableEditArea", 3);
        run.Choose("VariableEditBase", 1);
        run.Click("VariableEditObserved");
        await run.SaveVariableAsync();
        Assert.Equal("101", run.TextOf("Level", "VariableAddress"));

        run.PickVariable("Edit", "Level");

        Assert.Equal(["Level", "Tank 2", "101"], run.VariableForm);
        Assert.Equal((3, 1), (run.Find<ComboBox>("VariableEditArea").SelectedIndex, run.Find<ComboBox>("VariableEditBase").SelectedIndex));
        Assert.False(run.Find<CheckBox>("VariableEditObserved").IsChecked);

        run.Click("VariableEditObserved");
        run.Type("VariableEditName", "Height");
        await run.SaveVariableAsync();
        Assert.Equal(["Height"], run.TextsOf("VariableName"));
        await run.UntilValueAsync("Height", "1100");
        var sent = Assert.Single(run.Server.Requests);
        Assert.Equal((4, 100), (sent.Function, sent.Address));
        Assert.True(run.InVariable<Control>("Height", "VariableActions").IsFocused);
    }

    [AvaloniaFact(DisplayName = "VAR-43 the old value is gone as soon as another address is saved")]
    public async Task ForgetsOldValue()
    {
        using var run = await OpenAsync();
        await run.CreateVariableAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        run.Server.StaySilent();

        run.PickVariable("Edit", "Level");
        run.Type("VariableEditAddress", "8");
        await run.SaveVariableAsync();

        Assert.Null(run.ValueOf("Level"));
        Assert.Equal("Waiting for the first value…", run.StateOf("Level"));
    }

    [AvaloniaTheory(DisplayName = "VAR-12 a wrong name keeps the modal open with the reason next to it, and nothing is stored")]
    [InlineData("", "From 1 to 60 characters")]
    [InlineData("   ", "From 1 to 60 characters")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901", "From 1 to 60 characters")]
    [InlineData(" LEVEL ", "Another variable of this connection has this name")]
    public async Task RefusesName(string name, string reason)
    {
        using var run = await OpenAsync();
        await run.CreateVariableAsync("Level", "7");

        run.OpenNewVariable(name, "8");
        await run.SaveVariableAsync();

        Assert.True(run.IsEditingVariable);
        Assert.Equal(reason, run.ErrorOf("VariableEditName"));
        Assert.Single(Assert.Single(run.Stored).Variables);
        run.Type("VariableEditName", "Pump");
        Assert.Null(run.ErrorOf("VariableEditName"));
        await run.SaveVariableAsync();
        Assert.Equal(["Level", "Pump"], run.TextsOf("VariableName"));
    }

    [AvaloniaFact(DisplayName = "VAR-12 a variable keeps its own name when it is edited, also with other capitals, and another connection may use it")]
    public async Task AcceptsOwnName()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler", "Pump");
        await run.ConnectStoredAsync("Boiler");
        await run.CreateVariableAsync("Level", "7");
        run.PickVariable("Edit", "Level");
        run.Type("VariableEditName", "LEVEL");
        await run.SaveVariableAsync();
        Assert.Equal(["LEVEL"], run.TextsOf("VariableName"));
        await run.LeaveAsync();

        await run.ConnectStoredAsync("Pump");
        await run.CreateVariableAsync("Level", "7");
        Assert.Equal(["Level"], run.TextsOf("VariableName"));
    }

    [AvaloniaFact(DisplayName = "VAR-13 a description longer than 200 characters is refused next to it, with every other wrong field marked at once")]
    public async Task RefusesDescription()
    {
        using var run = await OpenAsync();
        run.OpenNewVariable("", "65536");
        run.Type("VariableEditDescription", new('a', 201));

        await run.SaveVariableAsync();

        Assert.Equal("Up to 200 characters", run.ErrorOf("VariableEditDescription"));
        Assert.Equal("From 0 to 65535", run.ErrorOf("VariableEditAddress"));
        Assert.NotNull(run.ErrorOf("VariableEditName"));
        Assert.Empty(Assert.Single(run.Stored).Variables);
    }

    [AvaloniaFact(DisplayName = "VAR-14 PLAN-61 two variables may have the same address when each one reads it in its own way")]
    public async Task AcceptsSameAddress()
    {
        using var run = await OpenAsync();
        await run.CreateVariableAsync("Level", "7");
        run.OpenNewVariable("Height", "7");
        run.ChooseInterpretation("Signed integer, 16 bits");
        await run.SaveVariableAsync();

        await run.UntilValueAsync("Level", "7");
        await run.UntilAsync(() => run.StateOf("Height") is "Waiting for the first value…" or null);
        Assert.Equal(["Height", "Level"], run.TextsOf("VariableName"));
    }

    [AvaloniaFact(DisplayName = "VAR-19 Remove asks with the name, Cancel changes nothing, and a confirmed removal does not return")]
    public async Task Removes()
    {
        using var folder = new TemporaryFolder();
        using var run = await OpenAsync(folder);
        await run.CreateVariableAsync("Level", "7");
        await run.CreateVariableAsync("Pump", "8");

        run.PickVariable("Remove", "Level");
        Assert.Equal(["Remove \"Level\"?", "This cannot be undone."], run.Question);
        await run.AnswerAsync("AnswerCancel");
        Assert.Equal(["Level", "Pump"], run.TextsOf("VariableName"));

        run.PickVariable("Remove", "Level");
        await run.AnswerAsync("AnswerConfirm");
        await run.SettleAsync();
        Assert.Equal(["Pump"], run.TextsOf("VariableName"));
        using var again = new ScreenRun(folder: folder);
        Assert.Equal("Pump", Assert.Single(Assert.Single(again.Stored).Variables).Name.Value);
    }

    [AvaloniaFact(DisplayName = "VAR-21 a variable that cannot be stored keeps the modal open with the reason and the typed values")]
    public async Task SaveFails()
    {
        using var run = await OpenAsync();
        await run.CreateVariableAsync("Level", "7");
        File.Delete(Path.Combine(run.Folder.Path, "openmodbus.db"));

        run.PickVariable("Edit", "Level");
        run.Type("VariableEditName", "Height");
        await run.SaveVariableAsync();

        Assert.True(run.IsEditingVariable);
        Assert.Equal([NotSaved], run.TextsOf("VariableEditMessage"));
        Assert.Equal(["Height", "", "7"], run.VariableForm);
        Assert.Equal(["Level"], run.TextsOf("VariableName"));
    }

    [AvaloniaFact(DisplayName = "VAR-21 a removal and a choice of Observed that cannot be stored say so, and the list stays as it was")]
    public async Task OtherWritesFail()
    {
        using var run = await OpenAsync();
        await run.CreateVariableAsync("Level", "7");
        File.Delete(Path.Combine(run.Folder.Path, "openmodbus.db"));

        await run.ToggleObservedAsync("Level");
        Assert.Equal([NotSaved], run.TextsOf("VariablesMessage"));
        Assert.True(run.InVariable<CheckBox>("Level", "VariableObserved").IsChecked);

        run.PickVariable("Remove", "Level");
        Assert.Empty(run.TextsOf("VariablesMessage"));
        await run.AnswerAsync("AnswerConfirm");
        await run.SettleAsync();
        Assert.Equal([NotSaved], run.TextsOf("VariablesMessage"));
        Assert.Equal(["Level"], run.TextsOf("VariableName"));
    }

    private static async Task<ScreenRun> OpenAsync(TemporaryFolder? folder = null)
    {
        var run = new ScreenRun(folder: folder);
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        return run;
    }

    private static Rect PlaceOf(ScreenRun run, Control control) => new(control.TranslatePoint(default, run.Window)!.Value, control.Bounds.Size);
}
