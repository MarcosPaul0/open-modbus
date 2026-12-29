using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>One connection of the list, with the list that carries out its actions.</summary>
/// <param name="Server">Where it connects to, in the language in use.</param>
internal sealed record ConnectionRow(ConnectionProfile Connection, string Server, ConnectionsViewModel List)
{
    public string Name => Connection.Name.Value;
}
