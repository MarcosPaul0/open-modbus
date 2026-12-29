using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Configuration;

/// <summary>A profile from a file. It has no ID, so it can never replace a stored one.</summary>
/// <param name="Variables">No two of them have the same name. Their IDs are new, because the file has none.</param>
public sealed record ImportedProfile(ProfileName Name, TcpSettings Settings, IReadOnlyList<Variable> Variables);
