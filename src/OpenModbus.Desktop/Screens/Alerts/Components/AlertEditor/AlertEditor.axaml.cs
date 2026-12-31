using Avalonia.Controls;
using Avalonia.Interactivity;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Alerts.Components;

internal sealed partial class AlertEditor : UserControl
{
    public AlertEditor()
    {
        InitializeComponent();
        _ = new ModalFocus(this, AlertEditName, "NewAlert", () => (DataContext as AlertEditorViewModel)?.CancelCommand, stop: null, SaveAlert);
    }

    /// <summary>The user goes on in the condition that was just added, which may be out of sight.</summary>
    private void OnVariableLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is ComboBox { DataContext: ConditionForm { IsAdded: true } } variable)
        {
            variable.Focus();
        }
    }
}
