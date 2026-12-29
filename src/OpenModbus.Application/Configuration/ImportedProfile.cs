using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>A profile from a file. It has no ID, so it can never replace a stored one.</summary>
public sealed record ImportedProfile(ProfileName Name, TcpSettings Settings);
