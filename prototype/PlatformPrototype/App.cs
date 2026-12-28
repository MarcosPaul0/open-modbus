using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Tmds.DBus.Protocol;

namespace OpenModbus.PlatformPrototype;

internal sealed class App(Texts texts, TimeProvider time) : Avalonia.Application
{
    public NativeNotifier Notifier { get; } = new();

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow(texts, Notifier, time);
            desktop.MainWindow = window;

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
}
