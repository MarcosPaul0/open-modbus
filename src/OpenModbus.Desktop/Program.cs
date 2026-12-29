using Avalonia;
using OpenModbus.Desktop.Composition;

namespace OpenModbus.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var services = CompositionRoot.Build(CompositionRoot.CreateServices());
        return CreateAppBuilder(services).UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    internal static AppBuilder CreateAppBuilder(IServiceProvider services) =>
        AppBuilder.Configure(() => new App(services)).WithInterFont().LogToTrace();

    /// <summary>Entry point that the Avalonia previewer finds by name.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        CreateAppBuilder(CompositionRoot.Build(CompositionRoot.CreateServices())).UsePlatformDetect();
}
