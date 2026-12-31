using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Configuration;

/// <summary>A profile from a file. It has no ID, so it can never replace a stored one.</summary>
/// <param name="Variables">No two of them have the same name, and each one fits in the limits of the grouping. Their IDs are new, because the file has none.</param>
public sealed record ImportedProfile(ProfileName Name, ConnectionSettings Settings, ReadingOptions Reading, IReadOnlyList<Variable> Variables);
