namespace OpenModbus.Domain.Connections;

/// <summary>How long to wait between the attempts to open a connection that dropped. They have no limit.</summary>
public static class ReconnectionWaits
{
    private const int LongestSeconds = 30;

    /// <summary>The wait before an attempt: 1 s, twice as long each time, and 30 s at most.</summary>
    /// <param name="number">Counted from 1.</param>
    public static TimeSpan Wait(int number) =>
        TimeSpan.FromSeconds(number > 5 ? LongestSeconds : 1 << (number - 1));
}
