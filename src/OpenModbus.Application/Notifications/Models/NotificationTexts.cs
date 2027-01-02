using OpenModbus.Application.Alerts;

namespace OpenModbus.Application.Notifications;

/// <summary>How what triggered is told. Only the interface knows the language, so it gives this.</summary>
/// <param name="Alert">Tells one event.</param>
/// <param name="Others">Tells only how many more there were. Always more than one.</param>
public sealed record NotificationTexts(Func<AlertEvent, Notification> Alert, Func<int, Notification> Others);
