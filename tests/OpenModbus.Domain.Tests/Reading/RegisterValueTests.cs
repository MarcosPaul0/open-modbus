using OpenModbus.Domain.Reading;

namespace OpenModbus.Domain.Tests.Reading;

public sealed class RegisterValueTests
{
    [Theory(DisplayName = "TCP-09 a register is shown in unsigned decimal, signed decimal and four-digit hexadecimal")]
    [InlineData(65531, -5, "0xFFFB")]
    [InlineData(4660, 4660, "0x1234")]
    [InlineData(0, 0, "0x0000")]
    [InlineData(32767, 32767, "0x7FFF")]
    [InlineData(32768, -32768, "0x8000")]
    [InlineData(65535, -1, "0xFFFF")]
    public void ShowsEveryForm(ushort value, short signed, string hexadecimal)
    {
        var register = new RegisterValue(value);

        Assert.Equal((value, signed, hexadecimal), (register.Unsigned, register.Signed, register.Hexadecimal));
    }

    [Theory(DisplayName = "TCP-37 the bits go from 15 to 0, the least significant")]
    [InlineData(65531, "1111111111111011")]
    [InlineData(1, "0000000000000001")]
    [InlineData(32768, "1000000000000000")]
    public void OrdersBits(ushort value, string expected)
    {
        var bits = new RegisterValue(value).Bits;

        Assert.Equal([15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0], bits.Select(bit => bit.Number));
        Assert.Equal(expected, string.Concat(bits.Select(bit => bit.IsActive ? '1' : '0')));
    }
}
