namespace OpenModbus.Domain.Reading;

/// <summary>How often a value is read, in milliseconds.</summary>
public sealed record ReadInterval
{
    public const int Min = 100;
    public const int Max = 3_600_000;

    private ReadInterval(int value) => Value = value;

    public static ReadInterval Default { get; } = new(1000);

    public int Value { get; }

    public static Result<ReadInterval> Create(int entered) =>
        entered is < Min or > Max ? InputError.IntervalOutOfRange : new ReadInterval(entered);

    /// <summary>The next multiple of the interval. All of them count from the same moment, so that different ones meet.</summary>
    /// <param name="elapsed">How long ago that moment was.</param>
    public TimeSpan NextAfter(TimeSpan elapsed)
    {
        var length = TimeSpan.FromMilliseconds(Value);
        return length * (elapsed.Ticks / length.Ticks + 1);
    }
}
