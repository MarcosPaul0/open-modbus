using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>A communication alert and the profile that it belongs to.</summary>
public sealed record OwnedCommunicationAlert(ProfileId Owner, CommunicationAlert Alert);
