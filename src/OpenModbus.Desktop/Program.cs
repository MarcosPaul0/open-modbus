using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Composition;

namespace OpenModbus.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var services = CreateServices();

        // No window exists yet, so nothing freezes while the configuration is read.
        services.GetRequiredService<LoadConfiguration>().ExecuteAsync(CancellationToken.None).GetAwaiter().GetResult();
        return CreateAppBuilder(services).UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    private static ServiceProvider CreateServices() =>
        CompositionRoot.Build(CompositionRoot.CreateServices(CompositionRoot.UserConfigurationFolder));

    internal static AppBuilder CreateAppBuilder(IServiceProvider services) =>
        AppBuilder.Configure(() => new App(services)).WithInterFont().LogToTrace();

    /// <summary>Entry point that the Avalonia previewer finds by name.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        CreateAppBuilder(CreateServices()).UsePlatformDetect();
}
