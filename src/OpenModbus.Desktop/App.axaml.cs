using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Background;
using OpenModbus.Application.Notifications;
using OpenModbus.Desktop.Shell;

namespace OpenModbus.Desktop;

internal sealed partial class App(IServiceProvider services) : Avalonia.Application
{
    // Without a reference it would stop to listen.
    private PosixSignalRegistration? _termination;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Nobody asks for them, because they only listen.
            _ = services.GetRequiredService<AlertNotifier>();
            _ = services.GetRequiredService<NotificationClicks>();
            var window = new MainWindow { DataContext = services.GetRequiredService<MainWindowViewModel>() };
            services.GetRequiredService<WindowPresence>().Attach(window);
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.MainWindow = window;
            PrepareExit(desktop, StartTray());
            services.GetRequiredService<SingleInstance>().Serve();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private TrayPresenter StartTray()
    {
        var tray = services.GetRequiredService<ITrayPresence>();
        var presenter = new TrayPresenter(this, tray, services.GetRequiredService<TrayMenu>());
        _ = tray.StartAsync();
        return presenter;
    }

    private void PrepareExit(IClassicDesktopStyleApplicationLifetime desktop, TrayPresenter tray)
    {
        var exit = services.GetRequiredService<ApplicationExit>();
        exit.Ended += (_, _) =>
        {
            tray.Dispose();
            desktop.TryShutdown();
        };

        // The session of the user ends, or the computer is turned off. Neither may wait for an answer.
        desktop.ShutdownRequested += (_, _) => exit.EndNow();
        _termination = PosixSignalRegistration.Create(PosixSignal.SIGTERM, signal =>
        {
            signal.Cancel = true;
            exit.EndNow();
        });
    }
}
