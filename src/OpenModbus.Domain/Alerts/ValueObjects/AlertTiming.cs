namespace OpenModbus.Domain.Alerts;

/// <summary>The two times that keep an alert from calling the user too often. 0 means no limit.</summary>
public sealed record AlertTiming
{
    /// <summary>One day.</summary>
    public const int MaxSeconds = 86_400;

    private AlertTiming(int secondsInCondition, int secondsBetween) => (SecondsInCondition, SecondsBetween) = (secondsInCondition, secondsBetween);

    public static AlertTiming None { get; } = new(0, 0);

    /// <summary>How long the result must be true before the alert triggers.</summary>
    public int SecondsInCondition { get; }

    /// <summary>How long after a notification the next one may come.</summary>
    public int SecondsBetween { get; }

    public static Result<AlertTiming> Create(int secondsInCondition, int secondsBetween) =>
        secondsInCondition is < 0 or > MaxSeconds || secondsBetween is < 0 or > MaxSeconds
            ? InputError.AlertTimeOutOfRange
            : new AlertTiming(secondsInCondition, secondsBetween);
}
