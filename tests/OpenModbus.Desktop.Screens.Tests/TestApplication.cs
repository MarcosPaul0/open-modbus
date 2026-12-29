using Avalonia;
using Avalonia.Headless;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Screens.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApplication))]

namespace OpenModbus.Desktop.Screens.Tests;

internal static class TestApplication
{
    // This application only gives the theme to the windows. It opens no configuration.
    public static AppBuilder BuildAvaloniaApp() =>
        Program.CreateAppBuilder(CompositionRoot.Build(CompositionRoot.CreateServices(Path.GetTempPath())))
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
