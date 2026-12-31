namespace OpenModbus.Domain.Alerts;

/// <summary>
/// The alert that every connection has, and that cannot be removed: the device stopped answering, or answers again.
/// </summary>
public sealed record CommunicationAlert(CommunicationNews News, AlertTiming Timing, bool IsEnabled)
{
    /// <summary>What a connection has until the user changes it.</summary>
    public static CommunicationAlert Default { get; } = new(CommunicationNews.Both, AlertTiming.None, IsEnabled: true);
}
