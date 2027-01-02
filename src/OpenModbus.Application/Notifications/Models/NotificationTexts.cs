using OpenModbus.Application.Alerts;

namespace OpenModbus.Application.Notifications;

/// <summary>How what triggered is told. Only the interface knows the language, so it gives this.</summary>
/// <param name="Alert">Tells one event.</param>
public sealed record NotificationTexts(Func<AlertEvent, Notification> Alert);
