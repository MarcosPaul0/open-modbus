using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>The communication alert at the top of the list, where every connection has one.</summary>
internal sealed class CommunicationRow(AlertsViewModel list) : ObservableObject
{
    public AlertsViewModel List => list;

    public CommunicationAlert Alert { get; private set; } = CommunicationAlert.Default;

    public string Name => Texts.CommunicationAlert;

    /// <summary>What it tells.</summary>
    public string News => Texts.NewsName(Alert.News);

    private Texts Texts => list.Texts;

    public void Show(CommunicationAlert alert)
    {
        Alert = alert;
        Refresh();
    }

    /// <summary>Shows everything again, as after a change of language.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);
}
