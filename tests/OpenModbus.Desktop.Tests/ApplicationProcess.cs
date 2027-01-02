using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Background;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Notifications;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Shell;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Tests;

/// <summary>
/// The whole application in a process of its own, without a display. The end of a process can only be proven from
/// outside, so this runs the executable of the tests again, which then is the application and not the tests.
/// </summary>
internal sealed class ApplicationProcess : IDisposable
{
    private const string Scenario = "OPENMODBUS_TEST_SCENARIO";
    private const string Folder = "OPENMODBUS_TEST_FOLDER";
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(30);
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("openmodbus-test-");
    private readonly Process _process;

    public ApplicationProcess(string scenario)
    {
        var start = new ProcessStartInfo("dotnet", [typeof(ApplicationProcess).Assembly.Location]) { RedirectStandardOutput = true, RedirectStandardInput = true };
        (start.Environment[Scenario], start.Environment[Folder]) = (scenario, _folder.FullName);
        _process = Process.Start(start)!;
    }

    public int Id => _process.Id;

    /// <summary>Waits until the scenario did its part.</summary>
    public async Task UntilReadyAsync(CancellationToken cancellationToken) =>
        Assert.Equal("ready", await _process.StandardOutput.ReadLineAsync(cancellationToken).AsTask().WaitAsync(_patience, cancellationToken));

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
        _folder.Delete(recursive: true);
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
        if (scenario is "hanging device")
        {
            services.AddSingleton<IModbusConnector, HangingConnector>();
        }

        int code;
        using (var provider = CompositionRoot.Build(services))
        {
            code = Program.Run([], provider, builder => builder.UseHeadless(new AvaloniaHeadlessPlatformOptions()).AfterSetup(_ => Start(scenario, provider)));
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
                _ = shown.Connections.ConnectCommand.ExecuteAsync(new ConnectionProfile(ProfileId.New(), ProfileName.Create("Boiler").Value!, new TcpSettings(
                    new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!)));
                break;
            case "typed changes":
                shown.Connections.NewCommand.Execute(null);
                shown.Connections.Editor!.Form.Name.Text = "Boiler";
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
                default:
                    services.GetRequiredService<ExitRequest>().AskCommand.Execute(null);
                    break;
            }
        }
    }

    /// <summary>A device, or a driver, that never answers and that nothing can interrupt.</summary>
    private sealed class HangingConnector : IModbusConnector
    {
        public Task<ConnectOutcome> ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken) => new TaskCompletionSource<ConnectOutcome>().Task;
    }
}
