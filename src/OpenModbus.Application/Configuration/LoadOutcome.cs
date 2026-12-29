using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

public abstract record LoadOutcome
{
    private LoadOutcome()
    {
    }

    public sealed record Loaded(IReadOnlyList<ConnectionProfile> Profiles, ProfileId? Selected, Language? Language) : LoadOutcome;

    /// <summary>Nothing was ever stored.</summary>
    public sealed record Empty : LoadOutcome;

    /// <summary>What was stored could not be understood. It was put aside, and the application starts again from nothing.</summary>
    public sealed record Replaced(string CopyPath) : LoadOutcome;

    /// <summary>What is stored may be good, but this run cannot use it. It must not be written to.</summary>
    public sealed record Blocked(StorageFailure Failure) : LoadOutcome;
}
