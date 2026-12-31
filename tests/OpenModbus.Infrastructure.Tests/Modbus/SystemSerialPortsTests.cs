using System.ComponentModel;
using OpenModbus.Infrastructure.Modbus;

namespace OpenModbus.Infrastructure.Tests.Modbus;

public sealed class SystemSerialPortsTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "RTU-02 each look asks the operating system again, and gives every name once, in the order of their numbers")]
    public async Task AsksEachTime()
    {
        string[] names = ["COM10", "COM2", "COM2"];
        var ports = new SystemSerialPorts { Names = () => names };
        Assert.Equal(["COM2", "COM10"], await ports.FindAsync(Token));

        names = ["/dev/ttyUSB1", "/dev/ttyUSB0", "/dev/ttyACM0"];

        Assert.Equal(["/dev/ttyACM0", "/dev/ttyUSB0", "/dev/ttyUSB1"], await ports.FindAsync(Token));
    }

    [Fact(DisplayName = "RTU-02 a system that cannot tell its ports has none to show")]
    public async Task SurvivesRefusal()
    {
        foreach (var error in new Exception[] { new Win32Exception(5), new UnauthorizedAccessException(), new IOException() })
        {
            Assert.Empty(await new SystemSerialPorts { Names = () => throw error }.FindAsync(Token));
        }
    }

    [Fact(DisplayName = "RTU-02 the real list of this computer can be read")]
    public async Task ReadsReal() => Assert.All(await new SystemSerialPorts().FindAsync(Token), name => Assert.NotEmpty(name));
}
