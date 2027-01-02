using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Background;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Notifications;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Shell;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Tests;

public sealed class ApplicationShellTests(ApplicationRun run) : IClassFixture<ApplicationRun>
{
    [Fact(DisplayName = "FOUND-09 the application shows one main window titled OpenModbus with its ViewModel from the container")]
    public void ShowsMainWindow()
    {
        Assert.Equal(1, run.WindowCount);
        Assert.True(run.WasVisible);
        Assert.Equal("OpenModbus", run.Title);
        Assert.Same(run.RegisteredViewModel, run.DataContext);
    }

    [Fact(DisplayName = "FOUND-11 BACK-20 BACK-32 closing the main window keeps the application, and Exit ends it with exit code 0")]
    public void OnlyExitEndsApplication()
    {
        Assert.True(run.OutlivedWindow);
        Assert.True(run.Ended);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact(DisplayName = "TCP-30 BACK-32 Exit during a read closes the connection and ends the application with exit code 0")]
    public void ExitDuringReadEndsApplication()
    {
        Assert.True(run.WasReading);
        Assert.True(run.Ended);
        Assert.Equal(0, run.ExitCode);
        Assert.True(run.ServerSawDeparture);
    }
}

/// <summary>
/// Runs the real desktop lifetime once, without a display, closes the window as a user would and then exits,
/// while a device keeps a read waiting.
/// </summary>
public sealed class ApplicationRun
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    public ApplicationRun()
    {
        using var server = SimulatedServer.Start();
        server.StaySilent();
        var folder = Directory.CreateTempSubdirectory("openmodbus-test-");
        var services = CompositionRoot.Build(CompositionRoot.CreateServices(folder.FullName)
            .AddSingleton<INotificationService, SilentNotificationService>()
            .AddSingleton<ITrayPresence, PresentTray>()
            .AddSingleton<IExitDeadline, NoExitDeadline>());
        // Program does the same before the window opens.
        services.GetRequiredService<LoadConfiguration>().ExecuteAsync(CancellationToken.None).GetAwaiter().GetResult();
        RegisteredViewModel = services.GetRequiredService<MainWindowViewModel>();

        var thread = new Thread(() => ExitCode = Program.CreateAppBuilder(services)
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .StartWithClassicDesktopLifetime([], lifetime => lifetime.Startup += (_, _) =>
                Dispatcher.UIThread.Post(() => _ = InspectAndExitAsync(lifetime, server, services.GetRequiredService<ExitRequest>()), DispatcherPriority.Background)))
        {
            IsBackground = true,
        };
        thread.Start();
        Ended = thread.Join(_timeout);

        // Program does the same when the lifetime returns.
        services.Dispose();
        folder.Delete(recursive: true);
        ServerSawDeparture = server.WaitForDeparturesAsync(1, CancellationToken.None).Wait(_timeout);
    }

    public object RegisteredViewModel { get; }
    public int WindowCount { get; private set; }
    public bool WasVisible { get; private set; }
    public string? Title { get; private set; }
    public object? DataContext { get; private set; }
    public bool Ended { get; }
    public bool WasReading { get; private set; }
    public bool OutlivedWindow { get; private set; }
    public bool ServerSawDeparture { get; }
    public int? ExitCode { get; private set; }

    private async Task InspectAndExitAsync(IClassicDesktopStyleApplicationLifetime lifetime, SimulatedServer server, ExitRequest exit)
    {
        Window window = lifetime.MainWindow!;
        WindowCount = lifetime.Windows.Count;
        WasVisible = window.IsVisible;
        Title = window.Title;
        DataContext = window.DataContext;

        var shown = (MainWindowViewModel)DataContext!;
        var connections = shown.Connections;
        connections.NewCommand.Execute(null);
        var editor = connections.Editor!;
        editor.Form.Name.Text = "Boiler";
        editor.Form.Tcp.Host.Text = SimulatedServer.Host;
        editor.Form.Tcp.Port.Text = $"{server.Port}";
        editor.Form.Tcp.Timeout.Text = "60000";
        await editor.SaveCommand.ExecuteAsync(null);
        await connections.ConnectCommand.ExecuteAsync(connections.Connections[0].Connection);
        var reading = shown.OpenConnection.Reading;
        reading.ReadCommand.Execute(null);
        await server.WaitForRequestsAsync(1, CancellationToken.None);
        WasReading = reading.IsRunning;
        window.Close();
        OutlivedWindow = !window.IsVisible && shown.OpenConnection.IsConnected;

        exit.AskCommand.Execute(null);
    }
}
