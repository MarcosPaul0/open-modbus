using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Background;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Notifications;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Shell;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Tests;

/// <summary>
/// The whole application in a process of its own, without a display. The end of a process can only be proven from
/// outside, so this runs the executable of the tests again, which then is the application and not the tests.
/// </summary>
internal sealed class ApplicationProcess : IDisposable
{
    private const string Scenario = "OPENMODBUS_TEST_SCENARIO";
    private const string Folder = "OPENMODBUS_TEST_FOLDER";
    private const string NoTray = "OPENMODBUS_TEST_NO_TRAY";
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(30);
    private readonly DirectoryInfo _folder;
    private readonly bool _ownsFolder;
    private readonly Process _process;

    /// <param name="running">Another one of the same user, which shares its configuration. Without it, this is the only one.</param>
    public ApplicationProcess(string scenario, ApplicationProcess? running = null, bool hasTray = true, params string[] arguments)
    {
        (_folder, _ownsFolder) = (running?._folder ?? Directory.CreateTempSubdirectory("openmodbus-test-"), running is null);
        var start = new ProcessStartInfo("dotnet", [typeof(ApplicationProcess).Assembly.Location, .. arguments]) { RedirectStandardOutput = true, RedirectStandardInput = true, RedirectStandardError = true };
        (start.Environment[Scenario], start.Environment[Folder]) = (scenario, _folder.FullName);
        start.Environment[NoTray] = hasTray ? null : "yes";
        _process = Process.Start(start)!;
    }

    public int Id => _process.Id;

    /// <summary>What it keeps on the disk.</summary>
    public string Configuration => _folder.FullName;

    /// <summary>Waits until the scenario did its part.</summary>
    public async Task UntilReadyAsync(CancellationToken cancellationToken) => Assert.Equal("ready", await ReadLineAsync(cancellationToken));

    /// <summary>The next thing that it tells, or null when it ended.</summary>
    public async Task<string?> ReadLineAsync(CancellationToken cancellationToken) =>
        await _process.StandardOutput.ReadLineAsync(cancellationToken).AsTask().WaitAsync(_patience, cancellationToken);

    /// <summary>Everything in its error output, after it ended.</summary>
    public Task<string> ReadErrorsAsync(CancellationToken cancellationToken) => _process.StandardError.ReadToEndAsync(cancellationToken);

    /// <summary>Ends it with no chance to do anything, as a crash does.</summary>
    public void Kill()
    {
        _process.Kill();
        _process.WaitForExit();
    }

    /// <summary>Lets the scenario take its last step.</summary>
    public async Task GoOnAsync()
    {
        await _process.StandardInput.WriteLineAsync("go");
        await _process.StandardInput.FlushAsync();
    }

    public async Task<int> UntilEndedAsync(CancellationToken cancellationToken)
    {
        await _process.WaitForExitAsync(cancellationToken).WaitAsync(_patience, cancellationToken);
        return _process.ExitCode;
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill();
            _process.WaitForExit();
        }

        _process.Dispose();
        if (_ownsFolder)
        {
            _folder.Delete(recursive: true);
        }
    }

#pragma warning disable CA2255 // The application must take the place of the test runner before it starts.
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void RunInsteadOfTests()
    {
        if (Environment.GetEnvironmentVariable(Scenario) is not { } scenario)
        {
            return;
        }

        var services = CompositionRoot.CreateServices(Environment.GetEnvironmentVariable(Folder)!)
            .AddSingleton<INotificationService, SilentNotificationService>()
            .AddSingleton<ITrayPresence, PresentTray>();
        if (Environment.GetEnvironmentVariable(NoTray) is not null)
        {
            services.AddSingleton<ITrayPresence, AbsentTray>();
        }

        if (scenario is "hanging device" or "hanging test" or "hanging variable test")
        {
            services.AddSingleton<IModbusConnector>(new HangingConnector(opens: scenario is "hanging variable test"));
        }

        int code;
        using (var provider = CompositionRoot.Build(services))
        {
            code = Program.Run(Environment.GetCommandLineArgs()[1..], provider, builder => builder.UseHeadless(new AvaloniaHeadlessPlatformOptions()).AfterSetup(_ => Start(scenario, provider)));
        }

        Environment.Exit(code);
    }

    private static void Start(string scenario, IServiceProvider services) =>
        Dispatcher.UIThread.Post(() => _ = ActAsync(scenario, services), DispatcherPriority.Background);

    private static async Task ActAsync(string scenario, IServiceProvider services)
    {
        var shown = services.GetRequiredService<MainWindowViewModel>();
        switch (scenario)
        {
            case "hanging device":
                _ = shown.Connections.ConnectCommand.ExecuteAsync(CreateConnection());
                break;
            case "hanging test":
                shown.Connections.EditCommand.Execute(CreateConnection());
                shown.Connections.Editor!.TestCommand.Execute(null);
                break;
            case "hanging variable test":
                await shown.Connections.ConnectCommand.ExecuteAsync(CreateConnection());
                shown.OpenConnection.Variables.NewCommand.Execute(null);
                while (shown.OpenConnection.Variables.Editor is null)
                {
                    await Task.Delay(10);
                }

                shown.OpenConnection.Variables.Editor.Form.Name.Text = "Level";
                shown.OpenConnection.Variables.Editor.TestCommand.Execute(null);
                break;
            case "typed changes":
                shown.Connections.NewCommand.Execute(null);
                shown.Connections.Editor!.Form.Name.Text = "Boiler";
                break;
            case "window state":
                var presence = services.GetRequiredService<WindowPresence>();
                Console.WriteLine(Describe());
                presence.Show();
                Console.WriteLine(Describe());
                break;
            case "hidden window" when Avalonia.Application.Current!.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow!.Close();

                // The first time it explains itself and remembers that, which a test must not take for the work of another one.
                while (!services.GetRequiredService<Workspace>().HasToldBackground)
                {
                    await Task.Delay(10);
                }

                await services.GetRequiredService<FinishWriting>().ExecuteAsync();
                desktop.MainWindow.PropertyChanged += (_, change) =>
                {
                    if (change.Property == Visual.IsVisibleProperty)
                    {
                        Console.WriteLine(desktop.MainWindow.IsVisible ? "shown" : "hidden");
                    }
                };
                break;
        }

        Console.WriteLine("ready");
        if (await Task.Run(Console.ReadLine) == "go")
        {
            switch (scenario)
            {
                case "typed changes" when Avalonia.Application.Current!.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop:
                    desktop.TryShutdown();
                    break;
                case "hanging test" when !shown.Connections.Editor!.IsTesting:
                case "hanging variable test" when !shown.OpenConnection.Variables.Editor!.IsTesting:
                    Console.WriteLine("no test is running");
                    break;
                case "hanging variable test":
                    services.GetRequiredService<ExitRequest>().AskCommand.Execute(null);
                    while (shown.Questions.Current is null)
                    {
                        await Task.Delay(10);
                    }

                    shown.Questions.Current.ReplyCommand.Execute(Answer.Confirm);
                    break;
                default:
                    services.GetRequiredService<ExitRequest>().AskCommand.Execute(null);
                    break;
            }
        }
    }

    private static string Describe() =>
        Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { IsVisible: true } window } ? $"{window.WindowState}" : "hidden";

    private static ConnectionProfile CreateConnection() => new(ProfileId.New(), ProfileName.Create("Boiler").Value!, new TcpSettings(
        new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!));

    /// <summary>A device, or a driver, that never answers and that nothing can interrupt.</summary>
    /// <param name="opens">Whether the connection opens, and only its reads never end.</param>
    private sealed class HangingConnector(bool opens) : IModbusConnector, IModbusConnection
    {
        public bool HasUnexpectedData => false;

        public Task<ConnectOutcome> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken) =>
            opens ? Task.FromResult<ConnectOutcome>(new ConnectOutcome.Opened(this)) : new TaskCompletionSource<ConnectOutcome>().Task;

        public Task<TimedOutcome> ReadAsync(UnitId unit, ReadRange range, ResponseTimeout timeout, CancellationToken cancellationToken) =>
            new TaskCompletionSource<TimedOutcome>().Task;

        public void Dispose()
        {
        }
    }
}
