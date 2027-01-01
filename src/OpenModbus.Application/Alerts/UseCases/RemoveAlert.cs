using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Alerts;

/// <summary>Removes an alert from its connection. What it triggered stays in the list of the session.</summary>
public sealed class RemoveAlert(Workspace workspace)
{
    public Task<SaveAlertOutcome> ExecuteAsync(ProfileId owner, AlertId id) =>
        workspace.RunAloneAsync(() =>
            workspace.PutAlertsAsync(workspace.Profiles.Single(profile => profile.Id == owner).Without(id), new() { RemovedAlerts = [id] }));
}
