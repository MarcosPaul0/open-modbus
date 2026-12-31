using System.ComponentModel;
using System.Globalization;
using System.IO.Ports;
using System.Security;
using OpenModbus.Application.Connections;

namespace OpenModbus.Infrastructure.Modbus;

internal sealed class SystemSerialPorts : ISerialPortList
{
    // COM2 comes before COM10.
    private static readonly StringComparer _byNumber = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering);

    /// <summary>Asks the operating system. A test replaces it.</summary>
    internal Func<string[]> Names { get; init; } = SerialPort.GetPortNames;

    /// <summary>In the background, because the system looks for them on the disk or in its registry.</summary>
    public Task<IReadOnlyList<string>> FindAsync(CancellationToken cancellationToken) => Task.Run(Find, cancellationToken);

    private IReadOnlyList<string> Find()
    {
        try
        {
            return [.. Names().Distinct().Order(_byNumber)];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or Win32Exception)
        {
            // The name of a port can still be typed.
            return [];
        }
    }
}
