namespace OpenModbus.Application.Connections;

/// <summary>The serial ports of this computer.</summary>
public interface ISerialPortList
{
    /// <returns>The names that the operating system has at this moment, or none when it cannot tell them.</returns>
    Task<IReadOnlyList<string>> FindAsync(CancellationToken cancellationToken);
}
