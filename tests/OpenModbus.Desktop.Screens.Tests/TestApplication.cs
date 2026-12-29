using Avalonia;
using Avalonia.Headless;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Screens.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApplication))]

namespace OpenModbus.Desktop.Screens.Tests;

internal static class TestApplication
{
    public static AppBuilder BuildAvaloniaApp() =>
        Program.CreateAppBuilder(CompositionRoot.Build(CompositionRoot.CreateServices()))
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
