using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>What one action of the user changes. A member left out changes nothing.</summary>
public sealed record ConfigurationChange
{
    /// <summary>Profiles to add, or to replace where the ID is already stored.</summary>
    public IReadOnlyList<ConnectionProfile> Put { get; init; } = [];

    public ProfileId? Removed { get; init; }

    public ProfileId? Selected { get; init; }

    public Language? Language { get; init; }
}
