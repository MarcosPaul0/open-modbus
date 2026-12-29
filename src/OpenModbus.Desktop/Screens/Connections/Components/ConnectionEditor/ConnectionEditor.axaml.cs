using Avalonia.Controls;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Connections.Components;

internal sealed partial class ConnectionEditor : UserControl
{
    public ConnectionEditor()
    {
        InitializeComponent();
        _ = new ModalFocus(this, EditName, "NewConnection", () => (DataContext as ConnectionEditorViewModel)?.CancelCommand, StopTest, Test, Save);
    }
}
