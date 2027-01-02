using OpenModbus.Application.Configuration;
using OpenModbus.Domain;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Alerts;

/// <summary>Adds an alert to a connection, or replaces the one with the same ID, which stays silenced for as long as it was.</summary>
public sealed class SaveAlert(Workspace workspace)
{
    /// <param name="isNew">Whether the connection does not have it yet.</param>
    public Task<SaveAlertOutcome> ExecuteAsync(ProfileId owner, AlertRule alert, bool isNew) =>
        workspace.RunAloneAsync<SaveAlertOutcome>(async () =>
        {
            var stored = workspace.Profiles.Single(profile => profile.Id == owner);
            var previous = stored.Alerts.FirstOrDefault(other => other.Id == alert.Id);
            if (!isNew && previous is null)
            {
                return new SaveAlertOutcome.Gone();
            }

            var saved = alert.WithSilence(previous?.SilencedUntil);
            var result = stored.With(saved);
            if (result.Value is not { } changed)
            {
                return result.Error == InputError.NameInUse ? new SaveAlertOutcome.NameInUse() : new SaveAlertOutcome.ConditionMismatch();
            }

            return await workspace.PutAlertsAsync(changed, new() { PutAlerts = [new(owner, saved)] }).ConfigureAwait(false);
        });
}
