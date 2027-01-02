using OpenModbus.Domain.Alerts;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>The communication alert at the top of the list, where every connection has one.</summary>
internal sealed class CommunicationRow(AlertsViewModel list) : AlertItem(list)
{
    public CommunicationAlert Alert { get; private set; } = CommunicationAlert.Default;

    public override AlertId? Id => null;

    public override string Name => Texts.CommunicationAlert;

    public override string Conditions => Texts.NewsName(Alert.News);

    public override bool IsEnabled => Alert.IsEnabled;

    public override bool CanRemove => false;

    protected override DateTimeOffset? SilencedUntil => Alert.SilencedUntil;

    public void Take(CommunicationAlert alert)
    {
        Alert = alert;
        Refresh();
    }
}
