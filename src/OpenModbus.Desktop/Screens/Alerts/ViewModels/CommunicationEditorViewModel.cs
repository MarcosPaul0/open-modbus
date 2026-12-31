using OpenModbus.Application.Alerts;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>The modal that changes the communication alert of a connection. Each opening has its own.</summary>
internal sealed class CommunicationEditorViewModel(ConnectionProfile owner, SaveCommunicationAlert saveAlert, Questions questions, Localizer localizer)
    : AlertModalViewModel(questions, localizer)
{
    public override string Title => Texts.EditCommunicationAlert;

    public CommunicationForm Form { get; } = new(localizer, owner.Communication);

    protected override bool IsChanged => Form.IsChanged;

    protected override Task<SaveAlertOutcome>? Store() => Form.Create() is { } chosen ? saveAlert.ExecuteAsync(owner.Id, chosen) : null;
}
