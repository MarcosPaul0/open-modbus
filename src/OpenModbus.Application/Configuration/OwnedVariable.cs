using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Configuration;

/// <summary>A variable and the profile that it belongs to.</summary>
public sealed record OwnedVariable(ProfileId Owner, Variable Variable);
