using OpenModbus.Application.Alerts;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>The modal that creates or changes one alert. Each opening has its own.</summary>
/// <param name="owner">The connection that the alert belongs to.</param>
/// <param name="alert">The alert to change, or null to create one.</param>
internal sealed class AlertEditorViewModel(ConnectionProfile owner, AlertRule? alert, SaveAlert saveAlert, Questions questions, Localizer localizer)
    : AlertModalViewModel(questions, localizer)
{
    public override string Title => alert is null ? Texts.NewAlert : Texts.EditAlert;

    public AlertForm Form { get; } = new(localizer, owner.Variables, alert);

    protected override bool IsChanged => Form.IsChanged;

    protected override Task<SaveAlertOutcome>? Store() => Form.Create() is { } typed ? saveAlert.ExecuteAsync(owner.Id, typed, isNew: alert is null) : null;

    protected override void RefuseName() => Form.Name.Refuse(texts => texts.AlertNameInUse);
}
