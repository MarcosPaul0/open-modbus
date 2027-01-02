using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace OpenModbus.Desktop.Screens.Tests.Background;

public sealed class ExitScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaTheory(DisplayName = "BACK-30 BACK-31 every screen has Exit, with its name, and it ends the application without a question")]
    [InlineData("Connections")]
    [InlineData("Settings")]
    [InlineData("Variables")]
    [InlineData("Reading")]
    [InlineData("Alerts")]
    public async Task ExitsFromScreen(string screen)
    {
        using var run = new ScreenRun("pt-BR");
        if (screen == "Settings")
        {
            run.OpenSettings();
        }
        else if (screen != "Connections")
        {
            await run.ConnectAsync(timeout: "60000");
            run.Click($"Show{screen}");
        }

        var exit = run.Find<Button>("Exit");
        Assert.Equal(("Sair", "Sair"), (AutomationProperties.GetName(exit), ToolTip.GetTip(exit)));
        run.Click(exit);

        Assert.False(run.IsAsking);
        await run.UntilEndedAsync();
        Assert.Equal((false, 1), (run.Window.IsVisible, run.Deadline.Starts));
    }

    [AvaloniaFact(DisplayName = "BACK-31 Exit from the tray shows the hidden window to ask about typed changes, and ends only after Discard")]
    public async Task AsksInWindow()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        run.OpenEdit("Boiler");
        run.Type("Unit", "99");
        run.CloseWindow();

        run.Exit();
        Assert.Equal((true, true, false), (run.Window.IsVisible, run.IsAsking, run.HasEnded));
        run.CloseWindow();
        run.Exit();
        Assert.Equal((true, true, false), (run.Window.IsVisible, run.IsAsking, run.HasEnded));
        await run.AnswerAsync("AnswerCancel");
        Assert.Equal((false, "99", 0), (run.HasEnded, run.Form[3], run.Deadline.Starts));

        run.Exit();
        await run.AnswerAsync("AnswerConfirm");
        await run.UntilEndedAsync();
    }

    [AvaloniaFact(DisplayName = "BACK-31 Exit during another question gives that one up, without what it would do")]
    public async Task GivesUpQuestion()
    {
        using var folder = new TemporaryFolder();
        using (var run = new ScreenRun(folder: folder))
        {
            await run.CreateAsync("Boiler");
            run.Pick("Remove", "Boiler");
            Assert.True(run.IsAsking);

            run.Exit();
            await run.UntilEndedAsync();
        }

        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Boiler"], again.Connections);
    }

    [AvaloniaTheory(DisplayName = "BACK-32 BACK-33 Exit during a request without an answer closes the connection, and nothing triggers")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClosesConnection(bool isOneOff)
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        if (!isOneOff)
        {
            await run.StoreElsewhereAsync("Level", "7");
            run.ShowVariables();
            await run.UntilValueAsync("Level", "7");
        }

        var requests = run.Server.Requests.Count;
        run.Server.StaySilent();
        if (isOneOff)
        {
            run.Click("Read");
        }
        else
        {
            await run.Time.NextCycleAsync(Token);
        }

        await run.Server.WaitForRequestsAsync(requests + 1, Token);

        run.Exit();
        await run.UntilEndedAsync();

        await run.Server.WaitForDeparturesAsync(1, Token);
        Assert.Empty(run.Triggered.Events);
        Assert.Equal(1, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "BACK-32 Exit while a connection is being opened gives it up")]
    public async Task GivesUpConnecting()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        await run.LeaveAsync();
        run.Connector.Opening = new TaskCompletionSource().Task;
        run.Click(run.InRow<Control>("Boiler", "Connect"));
        Assert.True(run.ViewModel.IsConnecting);

        run.Exit();
        await run.UntilEndedAsync();

        Assert.False(run.ShowsVariables);
        Assert.Equal(1, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "BACK-32 Exit during a reconnection ends it, and contacts the server no more")]
    public async Task EndsReconnection()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Server.Behavior = _ => Task.FromResult<Simulator.SimulatedReply>(new Simulator.SimulatedReply.Close());
        await run.ReadAsync();
        Assert.False(run.OpenConnection.IsConnected);
        var accepted = run.Server.AcceptedConnections;

        run.Exit();
        await run.UntilEndedAsync();
        run.Time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(accepted, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "BACK-32 an open file picker, where nothing is written, does not hold Exit")]
    public async Task IgnoresPicker()
    {
        using var run = new ScreenRun();
        run.Files.Waits = new TaskCompletionSource().Task;
        run.Click("Import");
        Assert.True(run.ViewModel.IsBusy);

        run.Exit();

        await run.UntilEndedAsync();
    }
}
