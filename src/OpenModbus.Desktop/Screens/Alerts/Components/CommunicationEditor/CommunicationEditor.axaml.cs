using Avalonia.Controls;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Alerts.Components;

internal sealed partial class CommunicationEditor : UserControl
{
    public CommunicationEditor()
    {
        InitializeComponent();
        _ = new ModalFocus(this, CommunicationNews, "NewAlert", () => (DataContext as CommunicationEditorViewModel)?.CancelCommand, stop: null, SaveAlert);
    }
}
