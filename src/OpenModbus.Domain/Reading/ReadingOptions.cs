namespace OpenModbus.Domain.Reading;

/// <summary>How the variables of a connection are read.</summary>
public sealed record ReadingOptions(Grouping Grouping)
{
    public static ReadingOptions Default { get; } = new(Grouping.Default);
}
