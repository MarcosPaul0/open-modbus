using OpenModbus.Application.Alerts;

namespace OpenModbus.Application.Notifications;

/// <summary>Delivers what triggers as notifications. It is the first channel of the alerts, which do not know it.</summary>
public sealed class AlertNotifier : IDisposable
{
    private readonly SessionAlerts _session;
    private readonly NotificationSender _sender;
    private readonly NotificationTexts _texts;

    public AlertNotifier(SessionAlerts session, NotificationSender sender, NotificationTexts texts)
    {
        (_session, _sender, _texts) = (session, sender, texts);
        session.Added += OnAdded;
    }

    public void Dispose() => _session.Added -= OnAdded;

    // It runs in the loop that reads the device, so it must only ask.
    private void OnAdded(object? sender, AlertEvent alert)
    {
        if (alert.Delivery == Delivery.Notified)
        {
            _ = _sender.SendAsync(() => _texts.Alert(alert));
        }
    }
}
