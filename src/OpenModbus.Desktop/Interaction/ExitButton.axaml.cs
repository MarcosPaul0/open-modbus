using Avalonia.Controls;

namespace OpenModbus.Desktop.Interaction;

/// <summary>Ends the application, because closing the window does not. Every screen has it in its header.</summary>
internal sealed partial class ExitButton : UserControl
{
    public ExitButton() => InitializeComponent();
}
