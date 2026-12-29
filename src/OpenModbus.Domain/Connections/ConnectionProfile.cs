namespace OpenModbus.Domain.Connections;

/// <summary>
/// The settings of a server under a name. A change makes a new one with the same ID,
/// so a change that could not be stored leaves the old one as it was.
/// </summary>
public sealed record ConnectionProfile(ProfileId Id, ProfileName Name, TcpSettings Settings);
