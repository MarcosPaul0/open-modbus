using OpenModbus.Application.Configuration;
using OpenModbus.Domain;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Alerts;

/// <summary>Adds an alert to a connection, or replaces the one with the same ID.</summary>
public sealed class SaveAlert(Workspace workspace)
{
    /// <param name="isNew">Whether the connection does not have it yet.</param>
    public Task<SaveAlertOutcome> ExecuteAsync(ProfileId owner, AlertRule alert, bool isNew) =>
        workspace.RunAloneAsync<SaveAlertOutcome>(async () =>
        {
            var stored = workspace.Profiles.Single(profile => profile.Id == owner);
            if (!isNew && !stored.Alerts.Any(other => other.Id == alert.Id))
            {
                return new SaveAlertOutcome.Gone();
            }

            var result = stored.With(alert);
            if (result.Value is not { } changed)
            {
                return result.Error == InputError.NameInUse ? new SaveAlertOutcome.NameInUse() : new SaveAlertOutcome.ConditionMismatch();
            }

            return await workspace.PutAlertsAsync(changed, new() { PutAlerts = [new(owner, alert)] }).ConfigureAwait(false);
        });
}
