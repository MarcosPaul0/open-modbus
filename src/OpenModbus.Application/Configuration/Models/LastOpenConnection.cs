using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>What was open the last time that it changed. It is a type of its own so that none differs from not changed.</summary>
/// <param name="Id">The connection, or null when the list was on screen.</param>
public sealed record LastOpenConnection(ProfileId? Id);
