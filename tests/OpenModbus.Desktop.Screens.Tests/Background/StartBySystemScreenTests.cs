using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Connections;
using OpenModbus.Domain.Connections;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Background;

public sealed class StartBySystemScreenTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact(DisplayName = "BACK-42 started by the system with a tray, the application begins hidden, and the tray opens its window")]
    public void BeginsHidden()
    {
        using var run = new ScreenRun(isBySystem: true);
        Assert.False(run.Window.IsVisible);

        run.PickInTray(0);

        Assert.True(run.Window.IsVisible);
        Assert.Equal(WindowState.Normal, run.Window.WindowState);
    }

    [AvaloniaFact(DisplayName = "BACK-42 started by the system without a tray, it begins minimized, and hides when the tray appears")]
    public async Task HidesWhenTrayAppears()
    {
        var answer = new TaskCompletionSource();
        using var run = new ScreenRun(isBySystem: true, hasTray: false, trayAnswered: answer.Task);
        Assert.False(run.Window.IsVisible);

        answer.SetResult();
        await run.UntilAsync(() => run.Window.IsVisible);
        Assert.Equal(WindowState.Minimized, run.Window.WindowState);

        run.Tray.IsAvailable = true;
        await run.UntilAsync(() => !run.Window.IsVisible);
    }

    [AvaloniaFact(DisplayName = "BACK-42 a window that the user restored stays when the tray appears")]
    public async Task KeepsRestoredWindow()
    {
        using var run = new ScreenRun(isBySystem: true, hasTray: false);
        await run.UntilAsync(() => run.Window.IsVisible);
        run.Window.WindowState = WindowState.Normal;

        run.Tray.IsAvailable = true;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(run.Window.IsVisible);
    }

    [AvaloniaFact(DisplayName = "BACK-43 started by the system, it opens the connection of the last run and observes its variables")]
    public async Task GoesOnWithLast()
    {
        using var server = SimulatedServer.Start();
        await LeaveOpenAsync(server);

        using var run = new ScreenRun(folder: _folder, server: server, isBySystem: true);

        await run.UntilAsync(() => run.OpenConnection.IsConnected);
        run.PickInTray(0);
        await run.UntilValueAsync("Level", "7");
        Assert.Equal("Boiler", run.OpenConnection.Name);
        Assert.Empty(run.Triggered.Events);
    }

    [AvaloniaFact(DisplayName = "BACK-44 BACK-46 while the server does not answer it goes on trying on the screen of the connection, tells the loss once, and then the return")]
    public async Task InsistsUntilServerAnswers()
    {
        using var server = SimulatedServer.Start();
        await LeaveOpenAsync(server);

        using var run = new ScreenRun(folder: _folder, server: server, isBySystem: true, refusal: ConnectionFailure.Refused);

        await run.UntilAsync(() => run.Triggered.Events.Count == 1);
        Assert.IsType<AlertCause.Loss>(run.Triggered.Events[0].Cause);
        Assert.Equal("Communication lost", (await run.Notifications.NextAsync(Token)).Title);
        run.PickInTray(0);
        await run.UntilAsync(() => run.OpenConnection.Progress == "Attempt 2 in 1 s");
        Assert.Equal("Reconnecting", run.OpenConnection.ConnectionState);
        Assert.StartsWith("\"Boiler\" was not connected.", run.OpenConnection.Notice, StringComparison.Ordinal);
        Assert.True(run.ShowsVariables);

        run.Connector.Refusal = null;
        await run.ReconnectAsync();
        await run.UntilValueAsync("Level", "7");
        await run.UntilAsync(() => run.Triggered.Events.Count == 2);
        Assert.IsType<AlertCause.Return>(run.Triggered.Events[0].Cause);
    }

    [AvaloniaFact(DisplayName = "BACK-45 started by the user, it begins on the list and contacts no server, and a later start by the system does the same")]
    public async Task UserBeginsOnList()
    {
        using var server = SimulatedServer.Start();
        await LeaveOpenAsync(server);
        var connections = server.AcceptedConnections;

        using (var run = new ScreenRun(folder: _folder, server: server))
        {
            Assert.Equal(["Boiler"], run.Connections);
            run.Exit();
            await run.UntilEndedAsync();
        }

        using var next = new ScreenRun(folder: _folder, server: server, isBySystem: true);
        next.PickInTray(0);
        Assert.Equal(["Boiler"], next.Connections);
        Assert.Equal(connections, server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "BACK-45 started by the system for the first time, it begins on the list")]
    public void BeginsOnListWithoutLast()
    {
        using var run = new ScreenRun(isBySystem: true);

        run.PickInTray(0);

        Assert.Equal(["Connections"], run.TextsOf("ScreenTitle"));
    }

    /// <summary>Boiler, with the variable Level, is open when the application ends.</summary>
    private async Task LeaveOpenAsync(SimulatedServer server)
    {
        using var run = new ScreenRun(folder: _folder, server: server);
        await run.ConnectAsync();
        await run.StoreNumberAsync("Level", 7);
        run.Exit();
        await run.UntilEndedAsync();
    }
}
