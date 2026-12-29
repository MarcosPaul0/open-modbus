using Avalonia.Controls;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Variables.Components;

internal sealed partial class VariableEditor : UserControl
{
    public VariableEditor()
    {
        InitializeComponent();
        _ = new ModalFocus(this, VariableEditName, "NewVariable", () => (DataContext as VariableEditorViewModel)?.CancelCommand, StopVariableTest, TestVariable, SaveVariable);
    }
}
