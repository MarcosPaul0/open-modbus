using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using OpenModbus.Application.Background;
using OpenModbus.Application.Notifications;
using OpenModbus.Desktop.Shell;

namespace OpenModbus.Desktop;

/// <param name="isBySystem">Whether the operating system started it, and not the user.</param>
internal sealed partial class App(IServiceProvider services, bool isBySystem) : Avalonia.Application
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
            var presence = services.GetRequiredService<WindowPresence>();
            presence.Attach(window);
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var tray = services.GetRequiredService<ITrayPresence>();
            PrepareExit(desktop, new(this, tray, services.GetRequiredService<TrayMenu>()));
            var trayAnswered = tray.StartAsync();
            if (isBySystem)
            {
                // Avalonia shows by itself the main window that it finds now.
                window.Opened += (_, _) => desktop.MainWindow = window;
                _ = presence.BeginHiddenAsync(trayAnswered);
            }
            else
            {
                desktop.MainWindow = window;
            }

            services.GetRequiredService<StartupConnection>().Begin(isBySystem);
            services.GetRequiredService<SingleInstance>().Serve();
        }

        base.OnFrameworkInitializationCompleted();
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
