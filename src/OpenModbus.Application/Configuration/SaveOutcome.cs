using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

public abstract record SaveOutcome
{
    private SaveOutcome()
    {
    }

    /// <summary>The profile is stored. It is never reported before.</summary>
    public sealed record Saved(ConnectionProfile Profile) : SaveOutcome;

    /// <summary>Another profile has the same name.</summary>
    public sealed record NameInUse : SaveOutcome;

    public sealed record Failed(StorageFailure Failure) : SaveOutcome;
}
