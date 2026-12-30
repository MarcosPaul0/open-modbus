using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace OpenModbus.Desktop.Screens.Variables.Components;

internal sealed partial class VariableTable : UserControl
{
    public VariableTable() => InitializeComponent();

    /// <summary>The variable that the user came to see may be far down the list. The focus goes to it, as the eyes do.</summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (DataContext is VariablesViewModel table && table.Rows.FirstOrDefault(row => row.IsHighlighted) is { } row)
        {
            VariableRows.ScrollIntoView(row);
            VariableRows.ContainerFromItem(row)?.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Name == "VariableActions")?.Focus();
        }
    }
}
