using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace OpenModbus.PlatformPrototype.Tests;

/// <summary>
/// Avalonia starts only once per process, so a test that needs another start, or that ends the
/// program, runs this test executable again with a scenario in its environment.
/// </summary>
internal static class ExitScenario
{
    private const string Variable = "PROTOTYPE_SCENARIO";

    public static async Task<(int ExitCode, string Output)> RunAsync(string scenario, string busAddress, Func<Task>? whenReady = null)
    {
        var start = new ProcessStartInfo("dotnet", [typeof(ExitScenario).Assembly.Location]) { RedirectStandardOutput = true, RedirectStandardInput = true };
        start.Environment[Variable] = scenario;
        start.Environment["DBUS_SESSION_BUS_ADDRESS"] = busAddress;
        using var process = Process.Start(start)!;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            if (whenReady is not null)
            {
                Assert.Equal("ready", await process.StandardOutput.ReadLineAsync(limit.Token));
                await whenReady();
                await process.StandardInput.WriteLineAsync("continue");
                await process.StandardInput.FlushAsync(limit.Token);
            }

            var output = await process.StandardOutput.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            return (process.ExitCode, output);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
            }
        }
    }

#pragma warning disable CA2255 // The scenario must replace the test runner before it starts.
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void RunInsteadOfTests()
    {
        if (Environment.GetEnvironmentVariable(Variable) is { } scenario)
        {
            Environment.Exit(Program.CreateAppBuilder(Texts.EnUs, TimeProvider.System)
                .UseHeadless(new AvaloniaHeadlessPlatformOptions())
                .StartWithClassicDesktopLifetime([], lifetime => lifetime.Startup += (_, _) =>
                    Dispatcher.UIThread.Post(() => Act(scenario, lifetime), DispatcherPriority.Background)));
        }
    }

    private static async void Act(string scenario, IClassicDesktopStyleApplicationLifetime lifetime)
    {
        var app = (App)Application.Current!;
        var window = (MainWindow)lifetime.MainWindow!;
        switch (scenario)
        {
            case "tray":
                await PrototypeRun.Until(window.TrayStatus, () => app.Tray.IsAvailable);
                window.Close();
                app.TrayIcon.Menu!.Items.Cast<NativeMenuItem>().Single(i => i.Header == "Exit").Command!.Execute(null);
                break;
            case "window":
                window.ExitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                break;
            case "late service":
                await PrototypeRun.Until(window.NotificationStatus, () => window.NotificationStatus.IsVisible);
                Console.WriteLine("ready");
                Console.ReadLine();
                await window.SendNotificationAsync();
                Console.WriteLine($"{window.NotificationStatus.IsVisible}");
                window.ExitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                break;
            case "no services":
                await PrototypeRun.Until(window.NotificationStatus, () => window.NotificationStatus.IsVisible);
                window.SendButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.Close();
                Console.WriteLine($"{window.NotificationStatus.Text}|{window.TrayStatus.Text}|{window.IsVisible}|{window.WindowState}");
                window.ExitButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                break;
        }
    }
}
