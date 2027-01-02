using OpenModbus.Application.Alerts;
using OpenModbus.Application.Notifications;

namespace OpenModbus.Desktop.Localization;

/// <summary>Tells what triggered in the language of the moment.</summary>
internal sealed class NotificationWriter(Localizer localizer, TimeProvider time)
{
    public Notification Write(AlertEvent alert)
    {
        var texts = localizer.Texts;
        var (title, fact) = alert.Cause switch
        {
            AlertCause.Conditions(_, var groups) => (alert.Alert!, texts.ValuesOf(groups.SelectMany(group => group.Conditions).Where(condition => condition.IsTrue == true))),
            AlertCause.Loss(var reason, var settings, _) => (texts.CommunicationLost, texts.Failure(reason, settings)),
            AlertCause.Return(var reason, var settings, _) => (texts.CommunicationRestored, texts.Failure(reason, settings)),
            _ => throw new InvalidOperationException($"Unknown cause: {alert.Cause}"),
        };
        return new(title, texts.Told(alert.Connection, fact, TimeZoneInfo.ConvertTime(alert.At, time.LocalTimeZone)), IsAlert: true);
    }

    /// <summary>Tells how many more triggered together with the ones that were told alone.</summary>
    public Notification WriteOthers(int count) => new(localizer.Texts.OtherAlerts(count), localizer.Texts.OtherAlertsHint, IsAlert: true);

    /// <summary>Tells where the application is after its window closes, and how to end it.</summary>
    public Notification WriteBackground() => new(localizer.Texts.GoesOnInTray, localizer.Texts.GoesOnInTrayHint, IsAlert: false);

    /// <summary>Lets the user see whether notifications reach them.</summary>
    public Notification WriteTest() => new(localizer.Texts.TestNotification, localizer.Texts.TestNotificationHint, IsAlert: false);
}
