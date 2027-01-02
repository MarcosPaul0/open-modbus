namespace OpenModbus.Domain.Alerts;

/// <summary>
/// The alert that every connection has, and that cannot be removed: the device stopped answering, or answers again.
/// </summary>
public sealed record CommunicationAlert(CommunicationNews News, AlertTiming Timing, bool IsEnabled)
{
    /// <summary>What a connection has until the user changes it.</summary>
    public static CommunicationAlert Default { get; } = new(CommunicationNews.Both, AlertTiming.None, IsEnabled: true);

    /// <summary>Until when it triggers without calling the user, or null.</summary>
    public DateTimeOffset? SilencedUntil { get; init; }

    /// <summary>Whether what one remembers is good for the other, which only a silence does not change.</summary>
    public bool EvaluatesTheSameAs(CommunicationAlert other) => this with { SilencedUntil = null } == other with { SilencedUntil = null };
}
