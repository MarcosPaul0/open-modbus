using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>An alert and the profile that it belongs to.</summary>
public sealed record OwnedAlert(ProfileId Owner, AlertRule Alert);
