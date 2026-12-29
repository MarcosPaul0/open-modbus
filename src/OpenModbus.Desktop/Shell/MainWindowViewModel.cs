using OpenModbus.Desktop.Screens.Connections;

namespace OpenModbus.Desktop.Shell;

internal sealed class MainWindowViewModel(ConnectionsViewModel connections)
{
    public string Title => "OpenModbus";

    public ConnectionsViewModel Connections { get; } = connections;
}
