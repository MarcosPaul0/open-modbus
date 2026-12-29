using System.Globalization;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Tests.Variables;

public sealed class NumberFormatTests
{
    [Theory(DisplayName = "VAR-30 VAR-31 the number is read x scale + offset, calculated in decimal")]
    [InlineData("3", "0.1", "0", "0.3")]
    [InlineData("123.456", "10", "0", "1234.56")]
    [InlineData("235", "0.1", "-50", "-26.5")]
    [InlineData("0", "5", "0", "0")]
    [InlineData("2", "-1000000000", "1000000000", "-1000000000")]
    [InlineData("1", "0.0000000001", "0", "0.0000000001")]
    [InlineData("18446744073709551615", "0.1", "0", "1844674407370955161.5")]
    public void Converts(string read, string scale, string offset, string expected) =>
        Assert.Equal(expected, Show(new VariableValue.Exact(Number(read)), scale, offset));

    [Theory(DisplayName = "VAR-31 a float has the digits that tell it from its neighbors, before and after the scale")]
    [InlineData(123.456f, "1", "123.456")]
    [InlineData(123.456f, "10", "1234.56")]
    [InlineData(0.1f, "3", "0.3")]
    [InlineData(-0f, "1", "0")]
    [InlineData(16777216f, "1", "16777216")]
    public void KeepsFloat(float read, string scale, string expected) => Assert.Equal(expected, Show(Float(read), scale));

    [Theory(DisplayName = "VAR-32 the chosen decimals are always shown, and a half is rounded away from zero")]
    [InlineData("2.5", 0, "3")]
    [InlineData("-2.5", 0, "-3")]
    [InlineData("0.125", 2, "0.13")]
    [InlineData("7", 2, "7.00")]
    [InlineData("7", 10, "7.0000000000")]
    [InlineData("-0.004", 2, "0.00")]
    [InlineData("0.0000000000499", 10, "0.0000000000")]
    public void Rounds(string number, int decimals, string expected) =>
        Assert.Equal(expected, ValueFormat.Show(new VariableValue.Exact(Number(number)), NumberDisplay.Create(decimals, "").Value, NumberFormatInfo.InvariantInfo));

    [Fact(DisplayName = "VAR-32 the chosen decimals also hold for the largest and the smallest floats")]
    public void RoundsExtremes()
    {
        var two = NumberDisplay.Create(2, "").Value;

        Assert.Matches("^1[0-9]{30}\\.00$", ValueFormat.Show(Float(1E+30f), two, NumberFormatInfo.InvariantInfo));
        Assert.Equal("0.00", ValueFormat.Show(Float(-1E-30f), two, NumberFormatInfo.InvariantInfo));
        Assert.Equal("0.0000000001", ValueFormat.Show(Float(5E-11f), NumberDisplay.Create(10, "").Value, NumberFormatInfo.InvariantInfo));
    }

    [Theory(DisplayName = "VAR-33 without decimals the number is not rounded and has no zero at the end")]
    [InlineData("1.50", "1.5")]
    [InlineData("100", "100")]
    [InlineData("0.12345678901234", "0.12345678901234")]
    public void ShowsAsItIs(string number, string expected) => Assert.Equal(expected, Show(new VariableValue.Exact(Number(number))));

    [Theory(DisplayName = "VAR-38 without decimals the very large and the very small are in scientific notation")]
    [InlineData(1E+28, "1E+28")]
    [InlineData(-1.5E+30, "-1.5E+30")]
    [InlineData(9.99E+27, "9990000000000000000000000000")]
    [InlineData(1E-10, "0.0000000001")]
    [InlineData(9.5E-11, "9.5E-11")]
    [InlineData(1.7976931348623157E+308, "1.7976931348623157E+308")]
    public void ShowsScientific(double number, string expected) => Assert.Equal(expected, Show(Double(number)));

    [Fact(DisplayName = "VAR-38 what counts is the number after the scale")]
    public void ScalesBeforeNotation()
    {
        Assert.Equal("1E-11", Show(new VariableValue.Exact(0.1m), "0.0000000001"));
        Assert.Equal("0.001", Show(Double(1E-12), "1000000000"));
        Assert.Equal("5000000000000000000000000000", Show(Double(1E+28), "0.5"));
        Assert.Equal("1.8E+28", Show(new VariableValue.Exact(18_000_000_000_000_000_000m), "1000000000"));
    }

    [Theory(DisplayName = "VAR-37 NaN and the infinities are shown as such, with no scale")]
    [InlineData(float.NaN, "NaN")]
    [InlineData(float.PositiveInfinity, "∞")]
    [InlineData(float.NegativeInfinity, "-∞")]
    public void ShowsNotFinite(float read, string expected)
    {
        Assert.Equal(expected, Show(Float(read), "-2", "5"));
        Assert.Equal(expected, ValueFormat.Show(Float(read), NumberDisplay.Create(3, "").Value, NumberFormatInfo.InvariantInfo));
    }

    [Theory(DisplayName = "VAR-34 a comma and a point are both accepted in what the user types")]
    [InlineData("0.1", "0.1")]
    [InlineData("0,1", "0.1")]
    [InlineData(" -12,50 ", "-12.5")]
    [InlineData("+3", "3")]
    [InlineData(".5", "0.5")]
    [InlineData("0.0000000001", "0.0000000001")]
    public void ParsesDecimal(string typed, string expected) => Assert.Equal(Number(expected), DecimalInput.Parse(typed));

    [Theory(DisplayName = "VAR-36 what is not a number with up to 10 decimals is refused")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("x")]
    [InlineData("1.000,5")]
    [InlineData("1,000,000")]
    [InlineData("1e3")]
    [InlineData("5.")]
    [InlineData("0.00000000001")]
    [InlineData("99999999999999999999999999999999999")]
    [InlineData("--1")]
    [InlineData("٣")]
    public void RefusesDecimal(string? typed) => Assert.Null(DecimalInput.Parse(typed));

    [Fact(DisplayName = "VAR-36 the scale and the offset go up to 1,000,000,000 in absolute value, and the scale is not 0")]
    public void LimitsConversion()
    {
        Assert.All([(1_000_000_000m, -1_000_000_000m), (-0.0000000001m, 0m)], pair => Assert.NotNull(Conversion.Create(pair.Item1, pair.Item2).Value));
        Assert.All([0m, 1_000_000_000.1m, -1_000_000_001m, 0.00000000001m, (decimal?)null], scale => Assert.Equal(InputError.ScaleInvalid, Conversion.Create(scale, 0).Error));
        Assert.All([1_000_000_000.1m, -1_000_000_001m, 0.00000000001m, (decimal?)null], offset => Assert.Equal(InputError.OffsetInvalid, Conversion.Create(1, offset).Error));
    }

    [Fact(DisplayName = "VAR-36 decimals go from 0 to 10 and the unit has up to 20 characters")]
    public void LimitsDisplay()
    {
        Assert.All([null, 0, 10], (int? decimals) => Assert.NotNull(NumberDisplay.Create(decimals, new string('a', 20)).Value));
        Assert.All([-1, 11], decimals => Assert.Equal(InputError.DecimalsOutOfRange, NumberDisplay.Create(decimals, "").Error));
        Assert.Equal(InputError.UnitTooLong, NumberDisplay.Create(null, new string('a', 21)).Error);
        Assert.Equal("°C", NumberDisplay.Create(null, " °C ").Value?.Unit);
    }

    private static decimal Number(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);

    private static VariableValue Float(float number)
    {
        var bits = BitConverter.SingleToUInt32Bits(number);
        return new Interpretation.Number(NumberType.Float32).Decode([(ushort)(bits >> 16), (ushort)bits]);
    }

    private static VariableValue Double(double number)
    {
        var bits = BitConverter.DoubleToUInt64Bits(number);
        return new Interpretation.Number(NumberType.Float64).Decode([(ushort)(bits >> 48), (ushort)(bits >> 32), (ushort)(bits >> 16), (ushort)bits]);
    }

    private static string Show(VariableValue read, string scale = "1", string offset = "0") =>
        ValueFormat.Show(Conversion.Create(Number(scale), Number(offset)).Value!.Apply(read), NumberDisplay.Plain, NumberFormatInfo.InvariantInfo);
}
