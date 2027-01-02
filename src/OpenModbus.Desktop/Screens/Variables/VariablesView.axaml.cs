using Avalonia.Controls;
using Avalonia.VisualTree;

namespace OpenModbus.Desktop.Screens.Variables;

internal sealed partial class VariablesView : UserControl
{
    public VariablesView()
    {
        InitializeComponent();

        // The button disappears with the message, and the focus would be lost with it.
        ClearFilter.Click += (_, _) => Toolbar.GetVisualDescendants().OfType<TextBox>().First().Focus();
    }
}
