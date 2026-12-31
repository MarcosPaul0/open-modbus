using OpenModbus.Domain.Connections;

namespace OpenModbus.Domain.Tests.Connections;

public sealed class SerialSettingsTests
{
    [Fact(DisplayName = "RTU-03 a typed port loses the spaces around it, and RTU-07 a blank one is refused")]
    public void ChecksPort()
    {
        Assert.Equal("/dev/ttyUSB0", SerialPortName.Create("  /dev/ttyUSB0 ").Value!.Value);
        Assert.All(["", "   ", null], entered => Assert.Equal(InputError.SerialPortRequired, SerialPortName.Create(entered).Error));
    }

    [Fact(DisplayName = "RTU-05 only the eight usual speeds are accepted")]
    public void ChecksSpeed()
    {
        Assert.Equal([1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200], BaudRate.Accepted);
        Assert.All(BaudRate.Accepted, speed => Assert.Equal(speed, BaudRate.Create(speed).Value!.Value));
        Assert.All([0, -1, 9601, 230400], speed => Assert.Equal(InputError.SpeedNotAccepted, BaudRate.Create(speed).Error));
    }

    [Theory(DisplayName = "RTU-07 the Unit ID of a serial device goes from 1 to 247")]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(247, true)]
    [InlineData(248, false)]
    [InlineData(255, false)]
    public void ChecksUnit(int unit, bool isAccepted)
    {
        var settings = RtuSettings.Create(Line(), UnitId.Create(unit).Value!, ResponseTimeout.Create(1000).Value!);

        Assert.Equal(isAccepted, settings.IsValid);
        Assert.Equal(isAccepted ? null : InputError.UnitIdOutOfRange, settings.Error);
    }

    [Theory(DisplayName = "RTU-22 frames are 3.5 characters apart up to 19200 bps, and 1.75 ms above")]
    [InlineData(1200, SerialParity.Even, StopBits.One, 32.08333)]
    [InlineData(9600, SerialParity.None, StopBits.One, 3.64583)]
    [InlineData(19200, SerialParity.Odd, StopBits.Two, 2.1875)]
    [InlineData(38400, SerialParity.Even, StopBits.One, 1.75)]
    [InlineData(115200, SerialParity.Even, StopBits.One, 1.75)]
    public void KeepsSilence(int speed, SerialParity parity, StopBits stop, double milliseconds) =>
        Assert.Equal(milliseconds, Line(speed, parity, stop).Silence.TotalMilliseconds, 0.0001);

    [Theory(DisplayName = "RTU-33 the time on the line counts every bit of a character")]
    [InlineData(SerialParity.Even, StopBits.One, 11)]
    [InlineData(SerialParity.None, StopBits.One, 10)]
    [InlineData(SerialParity.None, StopBits.Two, 11)]
    [InlineData(SerialParity.Odd, StopBits.Two, 12)]
    public void CountsBits(SerialParity parity, StopBits stop, int bits) =>
        Assert.Equal(100 * bits / 1200.0, Line(1200, parity, stop).TimeOf(100).TotalSeconds, 0.000001);

    [Fact(DisplayName = "RTU-11 the format of a line is written as in the manuals of the devices")]
    public void WritesFormat() =>
        Assert.Equal(["8E1", "8O2", "8N1"], [Line().Format, Line(9600, SerialParity.Odd, StopBits.Two).Format, Line(9600, SerialParity.None).Format]);

    [Fact(DisplayName = "RTU-53 a duplicated serial connection has the same settings")]
    public void Duplicates()
    {
        var meter = new ConnectionProfile(
            ProfileId.New(),
            ProfileName.Create("Meter").Value!,
            RtuSettings.Create(Line(9600, SerialParity.None, StopBits.Two), UnitId.Create(17).Value!, ResponseTimeout.Create(300).Value!).Value!);

        var copy = meter.Copy(ProfileName.Create("Meter (copy)").Value!);

        Assert.Equal(meter.Settings, copy.Settings);
        Assert.NotEqual(meter.Id, copy.Id);
    }

    private static SerialLine Line(int speed = 19200, SerialParity parity = SerialParity.Even, StopBits stop = StopBits.One) =>
        new(SerialPortName.Create("COM3").Value!, BaudRate.Create(speed).Value!, parity, stop);
}
