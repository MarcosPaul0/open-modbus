using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

public abstract record LoadOutcome
{
    private LoadOutcome()
    {
    }

    public sealed record Loaded(IReadOnlyList<ConnectionProfile> Profiles, ProfileId? Selected) : LoadOutcome;

    /// <summary>Nothing was ever stored.</summary>
    public sealed record Empty : LoadOutcome;
}
