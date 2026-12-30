namespace OpenModbus.Domain.Reading;

/// <summary>How the variables of a connection are read.</summary>
/// <param name="Interval">The one of every variable that has none of its own.</param>
public sealed record ReadingOptions(ReadInterval Interval, Grouping Grouping)
{
    public static ReadingOptions Default { get; } = new(ReadInterval.Default, Grouping.Default);
}
