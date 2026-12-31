using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Alerts;

/// <summary>Changes what a connection tells about its communication. It stays silenced for as long as it was.</summary>
public sealed class SaveCommunicationAlert(Workspace workspace)
{
    public Task<SaveAlertOutcome> ExecuteAsync(ProfileId owner, CommunicationAlert alert) =>
        workspace.RunAloneAsync(() =>
        {
            var stored = workspace.Profiles.Single(profile => profile.Id == owner);
            var saved = alert with { SilencedUntil = stored.Communication.SilencedUntil };
            return workspace.PutAlertsAsync(stored with { Communication = saved }, new() { PutCommunication = [new(owner, saved)] });
        });
}
