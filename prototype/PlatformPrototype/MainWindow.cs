using Avalonia;
using Avalonia.Controls;

namespace OpenModbus.PlatformPrototype;

internal sealed class MainWindow : Window
{
    private readonly Texts _texts;
    private readonly NativeNotifier _notifier;
    private readonly TrayDetector _tray;
    private readonly TimeProvider _time;

    public MainWindow(Texts texts, NativeNotifier notifier, TrayDetector tray, TimeProvider time)
    {
        (_texts, _notifier, _tray, _time) = (texts, notifier, tray, time);

        Title = "OpenModbus";
        Width = 420;
        Height = 240;
        SendButton = new Button { Content = texts.SendNotification };
        SendButton.Click += async (_, _) => await SendNotificationAsync();
        ExitButton = new Button { Content = texts.Exit };
        Content = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 12,
            Children = { TrayStatus, NotificationStatus, SendButton, ExitButton },
        };

        Opened += async (_, _) => ShowNotificationsAvailable(await notifier.IsAvailableAsync());
        Closing += KeepRunning;
        tray.Changed += OnTrayChanged;
        ShowTrayStatus();
    }

    public Button SendButton { get; }
    public Button ExitButton { get; }
    public TextBlock TrayStatus { get; } = new();
    public TextBlock NotificationStatus { get; } = new() { IsVisible = false };

    public async Task SendNotificationAsync()
    {
        var body = _texts.AlertBody(8.5, _time.GetLocalNow());
        ShowNotificationsAvailable(await _notifier.SendAsync(_texts.AlertName, body));
    }

    public void ShowNotificationsAvailable(bool available)
    {
        NotificationStatus.Text = available ? null : _texts.NotificationsUnavailable;
        NotificationStatus.IsVisible = !available;
    }

    public void Reopen()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void KeepRunning(object? sender, WindowClosingEventArgs e)
    {
        if (e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
        {
            return;
        }

        e.Cancel = true;
        if (_tray.IsAvailable)
        {
            Hide();
        }
        else
        {
            WindowState = WindowState.Minimized;
        }
    }

    private void OnTrayChanged()
    {
        ShowTrayStatus();

        // With no icon left, a hidden window would have no way back.
        if (!_tray.IsAvailable && !IsVisible)
        {
            // X11 ignores a minimized state that is set before the window is shown.
            Show();
            WindowState = WindowState.Minimized;
        }
    }

    private void ShowTrayStatus() =>
        TrayStatus.Text = _tray.IsAvailable ? _texts.TrayAvailable : _texts.TrayUnavailable;
}
