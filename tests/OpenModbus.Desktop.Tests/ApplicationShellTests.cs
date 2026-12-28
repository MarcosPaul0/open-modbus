using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Desktop.Composition;
using OpenModbus.Desktop.Shell;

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

    [Fact(DisplayName = "FOUND-11 closing the main window ends the application with exit code 0")]
    public void ClosingEndsApplication()
    {
        Assert.True(run.Ended);
        Assert.Equal(0, run.ExitCode);
    }
}

/// <summary>Runs the real desktop lifetime once, without a display, and closes the window as a user would.</summary>
public sealed class ApplicationRun
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    public ApplicationRun()
    {
        using var services = CompositionRoot.Build(CompositionRoot.CreateServices());
        RegisteredViewModel = services.GetRequiredService<MainWindowViewModel>();

        var thread = new Thread(() => ExitCode = Program.CreateAppBuilder(services)
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .StartWithClassicDesktopLifetime([], lifetime => lifetime.Startup += (_, _) =>
                Dispatcher.UIThread.Post(() => InspectAndClose(lifetime), DispatcherPriority.Background)))
        {
            IsBackground = true,
        };
        thread.Start();
        Ended = thread.Join(_timeout);
    }

    public object RegisteredViewModel { get; }
    public int WindowCount { get; private set; }
    public bool WasVisible { get; private set; }
    public string? Title { get; private set; }
    public object? DataContext { get; private set; }
    public bool Ended { get; }
    public int? ExitCode { get; private set; }

    private void InspectAndClose(IClassicDesktopStyleApplicationLifetime lifetime)
    {
        Window window = lifetime.MainWindow!;
        WindowCount = lifetime.Windows.Count;
        WasVisible = window.IsVisible;
        Title = window.Title;
        DataContext = window.DataContext;
        window.Close();
    }
}
