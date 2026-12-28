using Avalonia;
using Avalonia.Controls;

namespace OpenModbus.PlatformPrototype;

internal sealed class MainWindow : Window
{
    private readonly Texts _texts;
    private readonly NativeNotifier _notifier;
    private readonly TimeProvider _time;

    public MainWindow(Texts texts, NativeNotifier notifier, TimeProvider time)
    {
        (_texts, _notifier, _time) = (texts, notifier, time);

        Title = "OpenModbus";
        Width = 420;
        Height = 240;
        SendButton = new Button { Content = texts.SendNotification };
        SendButton.Click += async (_, _) => await SendNotificationAsync();
        Content = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 12,
            Children = { NotificationStatus, SendButton },
        };
        Opened += async (_, _) => ShowNotificationsAvailable(await notifier.IsAvailableAsync());
    }

    public Button SendButton { get; }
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
}
