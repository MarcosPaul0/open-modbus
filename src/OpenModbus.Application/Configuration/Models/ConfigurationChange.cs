using OpenModbus.Domain.Alerts;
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

    /// <summary>The variable to remove. Its alerts go with it only when they are in <see cref="RemovedAlerts"/>.</summary>
    public VariableId? RemovedVariable { get; init; }

    /// <summary>Alerts to add, or to replace where the ID is already stored.</summary>
    public IReadOnlyList<OwnedAlert> PutAlerts { get; init; } = [];

    public IReadOnlyList<AlertId> RemovedAlerts { get; init; } = [];

    /// <summary>The communication alerts to store in place of the ones that their profiles have.</summary>
    public IReadOnlyList<OwnedCommunicationAlert> PutCommunication { get; init; } = [];

    public Language? Language { get; init; }

    public LastOpenConnection? LastOpen { get; init; }

    /// <summary>Stores that the user knows where the application goes when the window closes.</summary>
    public bool ToldBackground { get; init; }

    /// <summary>What stores new profiles together with their variables and alerts, all of them or none.</summary>
    internal static ConfigurationChange Adding(IReadOnlyList<ConnectionProfile> profiles) => new()
    {
        Put = profiles,
        PutVariables = [.. profiles.SelectMany(profile => profile.Variables, (profile, variable) => new OwnedVariable(profile.Id, variable))],
        PutAlerts = [.. profiles.SelectMany(profile => profile.Alerts, (profile, alert) => new OwnedAlert(profile.Id, alert))],
        PutCommunication = [.. profiles.Where(profile => profile.Communication != CommunicationAlert.Default).Select(profile => new OwnedCommunicationAlert(profile.Id, profile.Communication))],
    };
}
