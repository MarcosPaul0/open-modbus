using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Alerts;

/// <summary>Keeps an alert from calling the user for some time. It is evaluated and listed as before.</summary>
public sealed class SilenceAlert(Workspace workspace, TimeProvider time)
{
    /// <param name="id">The alert, or null for the one about the communication.</param>
    /// <param name="period">Null ends the silence.</param>
    public Task<SaveAlertOutcome> ExecuteAsync(ProfileId owner, AlertId? id, SilencePeriod? period) =>
        workspace.RunAloneAsync<SaveAlertOutcome>(async () =>
        {
            var (stored, until) = (workspace.Profiles.Single(profile => profile.Id == owner), time.GetUtcNow() + period?.Length());
            if (id is null)
            {
                var communication = stored.Communication with { SilencedUntil = until };
                return await workspace.PutAlertsAsync(stored with { Communication = communication }, new() { PutCommunication = [new(owner, communication)] }).ConfigureAwait(false);
            }

            if (stored.Alerts.FirstOrDefault(alert => alert.Id == id)?.WithSilence(until) is not { } silenced)
            {
                return new SaveAlertOutcome.Gone();
            }

            return await workspace.PutAlertsAsync(stored.With(silenced).Value!, new() { PutAlerts = [new(owner, silenced)] }).ConfigureAwait(false);
        });
}
