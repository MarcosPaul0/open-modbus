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
}
