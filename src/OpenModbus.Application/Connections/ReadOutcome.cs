namespace OpenModbus.Application.Connections;

public abstract record ReadOutcome
{
    private ReadOutcome()
    {
    }

    /// <summary>One item per requested address. A bit is 0 or 1.</summary>
    public sealed record Values(IReadOnlyList<ushort> Items) : ReadOutcome;

    /// <summary>The device refused the request. The connection still works.</summary>
    public sealed record DeviceException(byte Code) : ReadOutcome;

    public sealed record Failed(ConnectionFailure Failure) : ReadOutcome;
}
