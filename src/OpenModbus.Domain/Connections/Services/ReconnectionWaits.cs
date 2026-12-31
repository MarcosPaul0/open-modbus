namespace OpenModbus.Domain.Connections;

/// <summary>How long and how often to insist on a connection that dropped.</summary>
public static class ReconnectionWaits
{
    public const int MaxAttempts = 20;

    private const int LongestSeconds = 30;

    /// <summary>The wait before an attempt: 1 s, twice as long each time, and 30 s at most.</summary>
    /// <param name="number">Counted from 1.</param>
    public static TimeSpan Wait(int number) =>
        TimeSpan.FromSeconds(number > 5 ? LongestSeconds : 1 << (number - 1));
}
