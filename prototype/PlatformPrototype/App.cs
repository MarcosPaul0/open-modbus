using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Tmds.DBus.Protocol;

namespace OpenModbus.PlatformPrototype;

internal sealed class App(Texts texts, TimeProvider time) : Avalonia.Application
{
    public NativeNotifier Notifier { get; } = new();
    public TrayDetector Tray { get; } = TrayDetector.For(Environment.OSVersion.Platform);
    public TrayIcon TrayIcon { get; } = new();

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var window = new MainWindow(texts, Notifier, Tray, time);
            window.ExitButton.Click += (_, _) => desktop.TryShutdown();
            desktop.MainWindow = window;

            TrayIcon.Icon = LoadIcon();
            TrayIcon.ToolTipText = "OpenModbus";
            TrayIcon.Menu = CreateMenu(texts, window, () => desktop.TryShutdown());
            TrayIcon.IsVisible = Tray.IsAvailable;
            Tray.Changed += () => TrayIcon.IsVisible = Tray.IsAvailable;
            TrayIcon.SetIcons(this, [TrayIcon]);
            _ = Tray.StartAsync();

            // The library sends from an async void method, so a refused notification arrives here
            // instead of at the caller, and would end the process.
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                if (e.Exception is DBusExceptionBase)
                {
                    e.Handled = true;
                    window.ShowNotificationsAvailable(false);
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    internal static NativeMenu CreateMenu(Texts texts, MainWindow window, Action exit) =>
    [
        new NativeMenuItem(texts.Open) { Command = new Command(window.Reopen) },
        new NativeMenuItem(texts.SendNotification) { Command = new Command(() => _ = window.SendNotificationAsync()) },
        new NativeMenuItem(texts.Exit) { Command = new Command(exit) },
    ];

    private static WindowIcon LoadIcon()
    {
        using var stream = typeof(App).Assembly.GetManifestResourceStream("prototype.ico")!;
        return new WindowIcon(stream);
    }
}
