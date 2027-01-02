using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Background;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Shell;

namespace OpenModbus.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var services = CreateServices();
        return Run(args, services, builder => builder.UsePlatformDetect().UseNotifications());
    }

    /// <param name="choosePlatform">Tests run the whole application without a display.</param>
    internal static int Run(string[] args, IServiceProvider services, Func<AppBuilder, AppBuilder> choosePlatform)
    {
        var isBySystem = StartArguments.AreBySystem(args);

        // Before the configuration, which belongs to the one that is running.
        if (!SingleInstance.TryStart(services.GetRequiredService<IInstanceGuard>(), isBySystem, services.GetRequiredService<Localizer>))
        {
            return 0;
        }

        var log = services.GetRequiredService<IErrorLog>();
        AppDomain.CurrentDomain.UnhandledException += (_, crash) => Tell(log, crash);

        // No window exists yet, so nothing freezes while the configuration is read.
        services.GetRequiredService<LoadConfiguration>().ExecuteAsync(CancellationToken.None).GetAwaiter().GetResult();
        return choosePlatform(CreateAppBuilder(services, isBySystem)).StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Leaves the cause of the end in the log, which is all that can still be done.</summary>
    internal static void Tell(IErrorLog log, UnhandledExceptionEventArgs crash)
    {
        if (crash.ExceptionObject is Exception error)
        {
            log.Write(new LogEntry.Crashed(error));
        }
    }

    private static ServiceProvider CreateServices() =>
        CompositionRoot.Build(CompositionRoot.CreateServices(CompositionRoot.UserConfigurationFolder));

    internal static AppBuilder CreateAppBuilder(IServiceProvider services, bool isBySystem = false) =>
        AppBuilder.Configure(() => new App(services, isBySystem)).WithInterFont().LogToTrace();

    /// <summary>Entry point that the Avalonia previewer finds by name.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        CreateAppBuilder(CreateServices()).UsePlatformDetect();
}
