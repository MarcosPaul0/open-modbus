namespace OpenModbus.Domain.Reading;

/// <summary>The part of the time that the device spends on the requests of the observation.</summary>
/// <param name="Share">1 is all the time. It may be more, and then the intervals are impossible.</param>
public sealed record EstimatedLoad(decimal Share)
{
    /// <param name="requests">The shortest interval among the variables of each request.</param>
    /// <param name="meanTime">How long a request takes, from sending to answer.</param>
    public static EstimatedLoad Of(IEnumerable<ReadInterval> requests, TimeSpan meanTime) =>
        new(requests.Sum(interval => (decimal)meanTime.Ticks / (interval.Value * TimeSpan.TicksPerMillisecond)));

    public int Percent => (int)Math.Min(int.MaxValue, Math.Round(Share * 100, MidpointRounding.AwayFromZero));

    public LoadLevel Level => Share switch
    {
        <= 0.80m => LoadLevel.Fine,
        <= 1.00m => LoadLevel.MayBeLate,
        _ => LoadLevel.Impossible,
    };
}
