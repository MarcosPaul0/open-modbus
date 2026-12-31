using Avalonia.Controls;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Alerts.Components;

internal sealed partial class AlertEditor : UserControl
{
    public AlertEditor()
    {
        InitializeComponent();
        _ = new ModalFocus(this, AlertEditName, "NewAlert", () => (DataContext as AlertEditorViewModel)?.CancelCommand, stop: null, SaveAlert);
    }
}
