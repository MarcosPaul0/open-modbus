namespace OpenModbus.Application.Notifications;

/// <summary>What the operating system shows to the user, as plain text and in the language of the moment.</summary>
/// <param name="IsAlert">Whether it tells of an alert, and not of the application itself.</param>
public sealed record Notification(string Title, string Body, bool IsAlert);
