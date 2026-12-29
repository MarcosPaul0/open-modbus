using OpenModbus.Domain.Connections;

namespace OpenModbus.Domain.Tests.Connections;

public sealed class ConnectionSettingsTests
{
    [Theory(DisplayName = "TCP-02 a port outside 1 to 65535 is refused")]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(65535, true)]
    [InlineData(65536, false)]
    public void ChecksPort(int entered, bool isValid) => AssertResult(TcpPort.Create(entered), isValid, InputError.PortOutOfRange);

    [Theory(DisplayName = "TCP-02 a Unit ID outside 0 to 255 is refused")]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(255, true)]
    [InlineData(256, false)]
    public void ChecksUnitId(int entered, bool isValid) => AssertResult(UnitId.Create(entered), isValid, InputError.UnitIdOutOfRange);

    [Theory(DisplayName = "TCP-02 a timeout outside 100 to 60000 ms is refused")]
    [InlineData(99, false)]
    [InlineData(100, true)]
    [InlineData(60000, true)]
    [InlineData(60001, false)]
    public void ChecksTimeout(int entered, bool isValid) => AssertResult(ResponseTimeout.Create(entered), isValid, InputError.TimeoutOutOfRange);

    [Theory(DisplayName = "TCP-02 a blank host is refused")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void RefusesBlankHost(string? entered) => Assert.Equal(InputError.HostRequired, ServerHost.Create(entered).Error);

    [Theory(DisplayName = "TCP-03 a name, an IPv4 or an IPv6 address is accepted without the spaces around it")]
    [InlineData(" plc.local ", "plc.local")]
    [InlineData("192.168.0.10", "192.168.0.10")]
    [InlineData("fe80::1 ", "fe80::1")]
    public void AcceptsHost(string entered, string host) => Assert.Equal(host, ServerHost.Create(entered).Value!.Value);

    private static void AssertResult<T>(Result<T> result, bool isValid, InputError error)
        where T : class
    {
        Assert.Equal(isValid, result.IsValid);
        Assert.Equal(isValid ? null : error, result.Error);
    }
}
