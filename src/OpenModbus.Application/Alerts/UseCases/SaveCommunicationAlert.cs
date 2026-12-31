using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Alerts;

/// <summary>Changes what a connection tells about its communication.</summary>
public sealed class SaveCommunicationAlert(Workspace workspace)
{
    public Task<SaveAlertOutcome> ExecuteAsync(ProfileId owner, CommunicationAlert alert) =>
        workspace.RunAloneAsync(() => workspace.PutAlertsAsync(
            workspace.Profiles.Single(profile => profile.Id == owner) with { Communication = alert },
            new() { PutCommunication = [new(owner, alert)] }));
}
