using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Configuration;

/// <summary>What one action of the user changes. A member left out changes nothing.</summary>
public sealed record ConfigurationChange
{
    /// <summary>
    /// Profiles to add, or to replace where the ID is already stored. Their variables are not written:
    /// the ones already stored stay, and new ones go in <see cref="PutVariables"/>.
    /// </summary>
    public IReadOnlyList<ConnectionProfile> Put { get; init; } = [];

    /// <summary>The profile to remove, with its variables.</summary>
    public ProfileId? Removed { get; init; }

    /// <summary>Variables to add, or to replace where the ID is already stored.</summary>
    public IReadOnlyList<OwnedVariable> PutVariables { get; init; } = [];

    public VariableId? RemovedVariable { get; init; }

    public Language? Language { get; init; }
}
