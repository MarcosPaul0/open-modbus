namespace OpenModbus.Application.Connections;

public abstract record ReadOutcome
{
    private ReadOutcome()
    {
    }

    /// <summary>One item per requested address. A bit is 0 or 1.</summary>
    public sealed record Values(IReadOnlyList<ushort> Items) : ReadOutcome;

    public sealed record Failed(ConnectionFailure Failure) : ReadOutcome;
}
