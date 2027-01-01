using OpenModbus.Application.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What the list of alerts can change without a form.</summary>
internal sealed class AlertChanges(SaveAlert saveAlert, SaveCommunicationAlert saveCommunication, RemoveAlert removeAlert, SilenceAlert silenceAlert, ObserveVariables observeVariables)
{
    /// <summary>Enables a disabled alert, and disables an enabled one.</summary>
    public Task<SaveAlertOutcome> ToggleAsync(ProfileId owner, AlertItem item) => item switch
    {
        AlertRow { Alert: var alert } => saveAlert.ExecuteAsync(owner, alert.WithEnabled(!alert.IsEnabled), isNew: false),
        CommunicationRow { Alert: var alert } => saveCommunication.ExecuteAsync(owner, alert with { IsEnabled = !alert.IsEnabled }),
        _ => throw new ArgumentOutOfRangeException(nameof(item)),
    };

    public Task<SaveAlertOutcome> RemoveAsync(ProfileId owner, AlertRow row) => removeAlert.ExecuteAsync(owner, row.Alert.Id);

    /// <param name="period">Null ends the silence.</param>
    public Task<SaveAlertOutcome> SilenceAsync(ProfileId owner, AlertItem item, SilencePeriod? period) => silenceAlert.ExecuteAsync(owner, item.Id, period);

    /// <summary>Observes every variable that the alert needs.</summary>
    public Task<SaveAlertOutcome> ObserveAsync(ProfileId owner, AlertItem item) =>
        observeVariables.ExecuteAsync(owner, [.. item.Status.Unavailable.Where(variable => variable.Reason == Unavailability.NotObserved).Select(variable => variable.Id)]);
}
