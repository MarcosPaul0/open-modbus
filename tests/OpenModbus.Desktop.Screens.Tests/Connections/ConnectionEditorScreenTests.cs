using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ConnectionEditorScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "PROF-06 New connection opens a modal with an empty name and the initial values, and the list does not change")]
    public async Task OpensNew()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        Assert.False(run.IsEditing);

        run.Click("NewConnection");

        Assert.Contains("New connection", run.TextsIn("Editor"));
        Assert.Equal(["", "", "502", "1", "1000"], run.Form);
        Assert.Equal(["Boiler"], run.Connections);
        Assert.True(run.Find<Control>("EditName").IsFocused);
    }

    [AvaloniaFact(DisplayName = "PROF-01 PROF-02 PROF-06 a saved connection keeps every value, Edit shows them, and saving again changes the same one")]
    public async Task EditsStored()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        run.OpenNew(" boiler ");
        run.Type("Unit", "17");
        run.Type("Timeout", "2500");
        await run.SaveAsync();
        string[] stored = ["boiler", SimulatedServer.Host, $"{run.Server.Port}", "17", "2500"];

        run.OpenEdit("boiler");
        Assert.Contains("Edit connection", run.TextsIn("Editor"));
        Assert.Equal(stored, run.Form);
        run.Type("EditName", "Boiler");
        run.Type("Unit", "7");
        await run.SaveAsync();

        Assert.False(run.IsEditing);
        Assert.Equal(["Boiler"], run.Connections);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Boiler", SimulatedServer.Host, $"{run.Server.Port}", "7", "2500"], again.FormOf("Boiler"));
    }

    [AvaloniaFact(DisplayName = "PROF-02 Save closes the modal, shows the connection on the list and tells that it was saved, without a test")]
    public async Task Saves()
    {
        using var run = new ScreenRun();
        run.OpenNew("Boiler");

        await run.SaveAsync();

        Assert.False(run.IsEditing);
        Assert.Equal(["Boiler"], run.Connections);
        Assert.Equal(["Connection saved"], run.TextsOf("Message"));
        Assert.Equal(0, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "PROF-03 saving with wrong fields keeps the modal open, shows the reason next to each one and stores nothing")]
    public async Task RefusesWrongFields()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        run.Click("NewConnection");
        run.Type("EditName", "  ");
        run.Type("Port", "0");

        await run.SaveAsync();

        Assert.True(run.IsEditing);
        Assert.Equal("From 1 to 60 characters", run.ErrorOf("EditName"));
        Assert.Equal("Enter a name or an IP address", run.ErrorOf("Host"));
        Assert.Equal("From 1 to 65535", run.ErrorOf("Port"));
        Assert.Null(run.ErrorOf("Unit"));
        Assert.Empty(run.Connections);
        using var again = new ScreenRun(folder: folder);
        Assert.Empty(again.Connections);

        run.Type("EditName", new string('a', 61));
        await run.SaveAsync();
        Assert.Equal("From 1 to 60 characters", run.ErrorOf("EditName"));
    }

    [AvaloniaFact(DisplayName = "PROF-04 a name in use, ignoring case and spaces, is refused next to the name, the modal stays open and nothing is stored")]
    public async Task RefusesRepeatedName()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Estação");
        run.OpenNew(" ESTAÇÃO ");

        await run.SaveAsync();

        Assert.True(run.IsEditing);
        Assert.Equal("Another connection has this name", run.ErrorOf("EditName"));
        Assert.Equal(["Estação"], run.Connections);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Estação"], again.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-05 a test uses what is typed, needs no name, stores nothing and shows its result in the modal")]
    public async Task TestsTypedValues()
    {
        using var run = new ScreenRun();
        run.OpenNew();
        run.Type("Unit", "9");

        await run.TestAsync();

        Assert.Equal(9, Assert.Single(run.Server.Requests).Unit);
        Assert.Equal(["Connection successful"], run.TextsOf("EditorMessage"));
        Assert.Empty(run.TextsOf("Message"));
        Assert.True(run.IsEditing);
        Assert.Null(run.ErrorOf("EditName"));
        Assert.Empty(run.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-47 while a test runs the fields and Save are disabled, and Stop test ends it")]
    public async Task WaitsForTest()
    {
        using var run = new ScreenRun();
        run.OpenNew("Boiler");
        string[] controls = ["EditName", "TypeTcp", "TypeRtu", "Host", "Port", "Unit", "Timeout", "Interval", "Advanced", "Save", "Test"];
        Assert.All(controls, name => Assert.True(run.Find<Control>(name).IsEffectivelyEnabled, name));
        run.Server.StaySilent();

        run.Click("Test");
        await run.Server.WaitForRequestsAsync(1, Token);
        Assert.All(controls, name => Assert.False(run.Find<Control>(name).IsEffectivelyEnabled, name));
        Assert.Equal(["Waiting for the device…"], run.TextsOf("Testing"));
        run.Click("StopTest");
        await run.Editor.TestCommand.ExecutionTask!;

        Assert.All(controls, name => Assert.True(run.Find<Control>(name).IsEffectivelyEnabled, name));
        Assert.Equal(["Cancelled"], run.TextsOf("EditorMessage"));
    }

    [AvaloniaFact(DisplayName = "PROF-06 the Tab key stays in the modal, and the focus returns to what opened it")]
    public void KeepsFocus()
    {
        using var run = new ScreenRun();
        run.Find<Control>("NewConnection").Focus();
        run.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        run.Window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.True(run.IsEditing);
        Assert.Contains("New connection", run.TextsIn("Editor"));

        List<string?> visited = [];
        for (var step = 0; step < 13; step++)
        {
            visited.Add(((Control)run.Window.FocusManager!.GetFocusedElement()!).Name);
            run.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        }

        Assert.Equal(["EditName", "TypeTcp", "TypeRtu", "Host", "Port", "Unit", "Timeout", "Interval", "Advanced", "Test", "CancelEdit", "Save", "EditName"], visited);
        run.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.False(run.IsEditing);
        Assert.True(run.Find<Control>("NewConnection").IsFocused);
    }

    [AvaloniaFact(DisplayName = "PROF-11 PROF-47 during a test and after it no key reaches the list behind the modal, and nothing typed is lost")]
    public async Task KeepsKeysDuringTest()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        run.OpenEdit("Boiler");
        run.Type("Unit", "99");
        run.Server.StaySilent();
        run.Find<Control>("Test").Focus();
        run.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await run.Server.WaitForRequestsAsync(1, Token);
        Assert.True(run.Find<Control>("StopTest").IsFocused);
        AssertTabStaysInModal(run, "StopTest", "CancelEdit");

        run.Find<Control>("StopTest").Focus();
        run.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await run.Editor.TestCommand.ExecutionTask!;
        Dispatcher.UIThread.RunJobs();

        Assert.True(run.Find<Control>("Test").IsFocused);
        AssertTabStaysInModal(run, "EditName", "TypeTcp", "TypeRtu", "Host", "Port", "Unit", "Timeout", "Interval", "Advanced", "Test", "CancelEdit", "Save");
        Assert.Equal("99", run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-04 PROF-11 after a name is refused no key reaches the list behind the modal")]
    public async Task KeepsKeysAfterRefusal()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler", "Pump");
        run.OpenEdit("Pump");
        run.Type("EditName", "Boiler");
        await run.SaveAsync();
        Assert.Equal("Another connection has this name", run.ErrorOf("EditName"));

        Assert.True(run.Find<Control>("Save").IsFocused);
        AssertTabStaysInModal(run, "EditName", "TypeTcp", "TypeRtu", "Host", "Port", "Unit", "Timeout", "Interval", "Advanced", "Test", "CancelEdit", "Save");
    }

    [AvaloniaFact(DisplayName = "PROF-11 PROF-47 keeping the changes after Escape stopped a test returns the focus to the modal")]
    public async Task KeepsKeysAfterEscape()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        run.OpenEdit("Boiler");
        run.Type("Unit", "99");
        run.Server.StaySilent();
        run.Click("Test");
        await run.Server.WaitForRequestsAsync(1, Token);

        run.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await run.Editor.TestCommand.ExecutionTask!;
        await run.SettleAsync();
        Assert.True(run.IsAsking);
        Assert.True(run.Find<Control>("AnswerCancel").IsFocused);
        await run.AnswerAsync("AnswerCancel");

        Assert.True(run.Find<Control>("Test").IsFocused);
        Assert.Equal("99", run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-11 PROF-47 no action of the list behind the modal does anything, however it is reached")]
    public async Task IgnoresListWhileEditing()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        run.OpenEdit("Boiler");
        run.Type("Unit", "99");
        var (list, editor, boiler) = (run.ViewModel, run.Editor, run.ViewModel.Connections[0].Connection);

        await list.ConnectCommand.ExecuteAsync(boiler);
        await list.NewCommand.ExecuteAsync(null);
        await list.EditCommand.ExecuteAsync(boiler);
        await list.DuplicateCommand.ExecuteAsync(boiler);
        await list.RemoveCommand.ExecuteAsync(boiler);
        await list.ExportCommand.ExecuteAsync(boiler);
        await list.ExportAllCommand.ExecuteAsync(null);
        await list.ImportCommand.ExecuteAsync(null);
        list.OpenSettingsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Same(editor, run.Editor);
        Assert.True(run.IsEditing);
        Assert.False(run.IsAsking);
        Assert.False(run.ShowsVariables);
        Assert.Equal(["Boiler"], run.Connections);
        Assert.Equal("99", run.Form[3]);
    }

    private static void AssertTabStaysInModal(ScreenRun run, params string[] controls)
    {
        HashSet<string?> visited = [];
        for (var step = 0; step < 12; step++)
        {
            run.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            visited.Add((run.Window.FocusManager!.GetFocusedElement() as Control)?.Name);
        }

        Assert.Equal(controls.Order(), visited.Order());
    }
}
