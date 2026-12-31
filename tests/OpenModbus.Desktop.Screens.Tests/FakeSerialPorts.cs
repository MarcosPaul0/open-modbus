using OpenModbus.Application.Connections;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>The serial ports that the computer has, for a test.</summary>
internal sealed class FakeSerialPorts : ISerialPortList
{
    public IReadOnlyList<string> Names { get; set; } = [];

    public Task<IReadOnlyList<string>> FindAsync(CancellationToken cancellationToken) => Task.FromResult(Names);
}
