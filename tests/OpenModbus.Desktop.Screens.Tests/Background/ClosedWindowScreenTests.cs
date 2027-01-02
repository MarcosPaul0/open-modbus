using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace OpenModbus.Desktop.Screens.Tests.Background;

public sealed class ClosedWindowScreenTests
{
    private const byte Coils = 1;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaFact(DisplayName = "BACK-20 BACK-27 closing the window hides it on any screen, and Open shows it on the same one")]
    public async Task HidesOnAnyScreen()
    {
        using var run = new ScreenRun();
        HideAndOpen("NewConnection");
        run.OpenSettings();
        HideAndOpen("Language");
        await run.LeaveSettingsAsync();
        await run.ConnectAsync(timeout: "60000");
        HideAndOpen("Read");
        run.ShowVariables();
        HideAndOpen("NewVariable");
        run.ShowAlerts();
        HideAndOpen("NewAlert");

        void HideAndOpen(string shown)
        {
            run.CloseWindow();
            Assert.Equal((false, false, false), (run.Window.IsVisible, run.IsAsking, run.HasEnded));
            run.PickInTray(0);
            Assert.Equal((true, WindowState.Normal, true), (run.Window.IsVisible, run.Window.WindowState, run.IsShown(shown)));
        }
    }

    [AvaloniaTheory(DisplayName = "BACK-20 BACK-22 with the window closed the reading goes on and an alert still sends its notification, with a tray or without one")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GoesOnInBackground(bool hasTray)
    {
        using var run = await OpenWithAlertAsync();
        run.Tray.IsAvailable = hasTray;

        run.CloseWindow();
        Assert.Equal(!hasTray, run.Window.IsVisible);
        Assert.Equal(hasTray ? WindowState.Normal : WindowState.Minimized, run.Window.WindowState);
        run.Server.Set(Coils, 1, 1);
        await run.Time.NextCycleAsync(Token);

        if (hasTray)
        {
            Assert.Equal("OpenModbus is still running", (await run.Notifications.NextAsync(Token)).Title);
        }

        Assert.Equal("Pump on", (await run.Notifications.NextAsync(Token)).Title);
        Assert.Equal("Connected", run.OpenConnection.ConnectionState);
    }

    [AvaloniaFact(DisplayName = "BACK-20 with the window closed a dropped connection is opened again")]
    public async Task ReconnectsInBackground()
    {
        using var run = await OpenWithAlertAsync();
        run.CloseWindow();
        var normal = run.Server.Behavior;
        run.Server.Behavior = _ => Task.FromResult<Simulator.SimulatedReply>(new Simulator.SimulatedReply.Close());
        await run.Time.NextCycleAsync(Token);
        await run.UntilAsync(() => !run.OpenConnection.IsConnected);

        run.Server.Behavior = normal;
        await run.Time.NextCycleAsync(Token);

        await run.UntilAsync(() => run.OpenConnection.IsConnected);
        Assert.False(run.Window.IsVisible);
    }

    [AvaloniaFact(DisplayName = "BACK-23 when the tray disappears a hidden window comes back minimized, and one on screen stays as it is")]
    public void ComesBackWithoutTray()
    {
        using var run = new ScreenRun();
        run.Tray.IsAvailable = false;
        Assert.True(run.IsShown("NewConnection"));
        Assert.Equal(WindowState.Normal, run.Window.WindowState);

        run.Tray.IsAvailable = true;
        run.CloseWindow();
        run.Tray.IsAvailable = false;
        Assert.True(run.IsShown("NewConnection"));
        Assert.Equal((true, WindowState.Minimized), (run.Window.IsVisible, run.Window.WindowState));
    }

    [AvaloniaFact(DisplayName = "BACK-24 closing the window with a form or a question open asks nothing, and both are there when it is shown again")]
    public async Task KeepsForm()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        run.OpenEdit("Boiler");
        run.Type("Unit", "99");
        run.CloseWindow();
        Assert.Equal((false, false), (run.Window.IsVisible, run.IsAsking));
        run.PickInTray(0);
        Assert.Equal("99", run.Form[3]);

        run.Click("CancelEdit");
        Assert.True(run.IsAsking);
        run.CloseWindow();
        Assert.False(run.Window.IsVisible);
        run.PickInTray(0);
        Assert.Equal(["Discard the changes?", "What you typed was not saved."], run.Question);
        await run.AnswerAsync("AnswerCancel");
        Assert.Equal("99", run.Form[3]);
    }

    [AvaloniaTheory(DisplayName = "BACK-25 closing the window pauses a one-off reading, with its last values, and the connection stays open")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PausesReading(bool hasTray)
    {
        using var run = new ScreenRun();
        run.Tray.IsAvailable = hasTray;
        await run.ConnectAsync(timeout: "60000");
        await run.ReadAsync();
        Assert.True(run.Reading.IsRunning);
        var rows = run.Reading.Rows.Count;

        run.CloseWindow();

        await run.UntilAsync(() => !run.Reading.IsRunning);
        Assert.Equal((rows, true), (run.Reading.Rows.Count, run.OpenConnection.IsConnected));
        run.PickInTray(0);
        Assert.Equal(["Paused. These are the last values read."], run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "BACK-27 Open and a click on the icon bring back a minimized window as it was, also when it was maximized")]
    public void RestoresWindow()
    {
        using var run = new ScreenRun();
        run.Window.WindowState = WindowState.Maximized;
        run.Window.WindowState = WindowState.Minimized;
        run.PickInTray(0);
        Assert.Equal(WindowState.Maximized, run.Window.WindowState);

        run.Window.WindowState = WindowState.Normal;
        run.CloseWindow();
        run.TrayIcon.Command!.Execute(null);
        Assert.True(run.IsShown("NewConnection"));
        Assert.Equal((true, WindowState.Normal, true), (run.Window.IsVisible, run.Window.WindowState, run.Window.IsActive));
    }

    private static async Task<ScreenRun> OpenWithAlertAsync()
    {
        var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        run.Server.Set(Coils, 1, 0);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        await run.UntilValueAsync("Pump", "0");
        run.ShowAlerts();
        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();
        return run;
    }
}
