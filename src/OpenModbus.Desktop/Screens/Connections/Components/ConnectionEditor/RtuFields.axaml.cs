using Avalonia.Controls;
using Avalonia.Threading;

namespace OpenModbus.Desktop.Screens.Connections.Components;

internal sealed partial class RtuFields : UserControl
{
    public RtuFields()
    {
        InitializeComponent();
        SerialPort.DropDownOpened += async (_, _) => await ShowPortsAsync();
    }

    private async Task ShowPortsAsync()
    {
        if (DataContext is RtuForm form)
        {
            await form.FindPortsCommand.ExecuteAsync(null);

            if (form.Ports.Count == 0)
            {
                // An empty list would only cover the hint below the field. It cannot close while it is still opening.
                Dispatcher.UIThread.Post(() => SerialPort.IsDropDownOpen = false);
            }
        }
    }
}
