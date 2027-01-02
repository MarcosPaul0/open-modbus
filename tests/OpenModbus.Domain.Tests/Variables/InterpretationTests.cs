using System.Globalization;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Tests.Variables;

public sealed class InterpretationTests
{
    [Theory(DisplayName = "VAR-25 the float 123.456 is the same in the four orders that a device may send it")]
    [InlineData(RegisterOrder.Abcd, 0x42F6, 0xE979)]
    [InlineData(RegisterOrder.Cdab, 0xE979, 0x42F6)]
    [InlineData(RegisterOrder.Badc, 0xF642, 0x79E9)]
    [InlineData(RegisterOrder.Dcba, 0x79E9, 0xF642)]
    public void OrdersTwoRegisters(RegisterOrder order, int first, int second) =>
        Assert.Equal("123.456", Show(new Interpretation.Number(NumberType.Float32, order), first, second));

    [Theory(DisplayName = "VAR-23 with four registers CDAB reverses the registers, BADC swaps the bytes of each and DCBA does both")]
    [InlineData(RegisterOrder.Abcd, 0x0102, 0x0304, 0x0506, 0x0708)]
    [InlineData(RegisterOrder.Cdab, 0x0708, 0x0506, 0x0304, 0x0102)]
    [InlineData(RegisterOrder.Badc, 0x0201, 0x0403, 0x0605, 0x0807)]
    [InlineData(RegisterOrder.Dcba, 0x0807, 0x0605, 0x0403, 0x0201)]
    public void OrdersFourRegisters(RegisterOrder order, params int[] registers) =>
        Assert.Equal($"{0x0102030405060708}", Show(new Interpretation.Number(NumberType.UInt64, order), registers));

    [Theory(DisplayName = "VAR-22 each type of number takes its registers and its sign")]
    [InlineData(NumberType.UInt16, "65535", 0xFFFF)]
    [InlineData(NumberType.Int16, "-1", 0xFFFF)]
    [InlineData(NumberType.Int16, "-32768", 0x8000)]
    [InlineData(NumberType.UInt32, "4294967295", 0xFFFF, 0xFFFF)]
    [InlineData(NumberType.Int32, "-2147483648", 0x8000, 0)]
    [InlineData(NumberType.Int32, "65536", 1, 0)]
    [InlineData(NumberType.UInt64, "18446744073709551615", 0xFFFF, 0xFFFF, 0xFFFF, 0xFFFF)]
    [InlineData(NumberType.Int64, "9223372036854775807", 0x7FFF, 0xFFFF, 0xFFFF, 0xFFFF)]
    [InlineData(NumberType.Int64, "-9223372036854775808", 0x8000, 0, 0, 0)]
    [InlineData(NumberType.Float32, "-0.5", 0xBF00, 0)]
    [InlineData(NumberType.Float32, "0", 0x8000, 0)]
    [InlineData(NumberType.Float64, "0.1", 0x3FB9, 0x9999, 0x9999, 0x999A)]
    public void DecodesNumbers(NumberType type, string expected, params int[] registers)
    {
        var interpretation = new Interpretation.Number(type);

        Assert.Equal(registers.Length, interpretation.Quantity);
        Assert.Equal(expected, Show(interpretation, registers));
    }

    [Fact(DisplayName = "VAR-24 one register has no order to choose, whichever is asked for")]
    public void IgnoresOrderOfOneRegister()
    {
        var number = new Interpretation.Number(NumberType.UInt16, RegisterOrder.Dcba);

        Assert.Equal(RegisterOrder.Abcd, number.Order);
        Assert.Equal("258", Show(number, 0x0102));
    }

    [Theory(DisplayName = "VAR-22 VAR-39 bit 0 is the least significant and bit 15 the most, shown as 0 or 1")]
    [InlineData(0, 0x0001, "1")]
    [InlineData(0, 0xFFFE, "0")]
    [InlineData(15, 0x8000, "1")]
    [InlineData(15, 0x7FFF, "0")]
    [InlineData(3, 0x0008, "1")]
    public void TakesBit(int position, int register, string expected) =>
        Assert.Equal(expected, Show(new Interpretation.Bit(BitNumber.Create(position).Value!), register));

    [Theory(DisplayName = "VAR-39 a coil or a discrete input is shown as 0 or 1")]
    [InlineData(0, "0")]
    [InlineData(1, "1")]
    public void ShowsState(int read, string expected) => Assert.Equal(expected, Show(new Interpretation.State(), read));

    [Theory(DisplayName = "VAR-27 a text ends at the first null, has no spaces at its end and marks each byte that cannot be printed")]
    [InlineData("AB", false, 0x4142)]
    [InlineData("BA", true, 0x4142)]
    [InlineData("A", false, 0x4100, 0x4243)]
    [InlineData("", false, 0x0041)]
    [InlineData("  A B", false, 0x2020, 0x4120, 0x4220, 0x2020)]
    [InlineData("A·~·", false, 0x411F, 0x7E7F)]
    [InlineData("··", false, 0xC3A9)]
    [InlineData("A", false, 0x4120, 0x0042)]
    public void DecodesText(string expected, bool swaps, params int[] registers) =>
        Assert.Equal(expected, Show(new Interpretation.Text(TextLength.Create(registers.Length).Value!, swaps), registers));

    [Fact(DisplayName = "VAR-28 a bit goes from 0 to 15 and a text from 1 to 125 registers")]
    public void LimitsFields()
    {
        Assert.All([0, 15], position => Assert.NotNull(BitNumber.Create(position).Value));
        Assert.All([-1, 16], position => Assert.Null(BitNumber.Create(position).Value));
        Assert.All([1, 125], length => Assert.NotNull(TextLength.Create(length).Value));
        Assert.All([0, 126], length => Assert.Null(TextLength.Create(length).Value));
    }

    [Fact(DisplayName = "VAR-28 a value whose last register would pass the address 65535 is refused")]
    public void RefusesValueThatPassesEnd()
    {
        Assert.NotNull(Create(ModbusArea.HoldingRegisters, 65_534, new Interpretation.Number(NumberType.Float32)).Value);
        Assert.Equal(InputError.AddressOutOfRange, Create(ModbusArea.HoldingRegisters, 65_535, new Interpretation.Number(NumberType.Float32)).Error);
    }

    [Fact(DisplayName = "VAR-22 an area of bits has no interpretation, and one of registers always has")]
    public void RefusesMismatch()
    {
        Assert.NotNull(Create(ModbusArea.Coils, 0, new Interpretation.State()).Value);
        Assert.Equal(InputError.InterpretationMismatch, Create(ModbusArea.InputRegisters, 0, new Interpretation.State()).Error);
        Assert.Equal(InputError.InterpretationMismatch, Create(ModbusArea.DiscreteInputs, 0, new Interpretation.Number(NumberType.UInt16)).Error);
    }

    private static string Show(Interpretation interpretation, params int[] read) =>
        ValueFormat.Show(interpretation.Decode([.. read.Select(item => (ushort)item)]), (interpretation as Interpretation.Number)?.Display, NumberFormatInfo.InvariantInfo);

    private static Result<Variable> Create(ModbusArea area, int address, Interpretation interpretation) => Variable.Create(
        VariableId.New(),
        VariableName.Create("Level").Value!,
        VariableDescription.Create("").Value!,
        area,
        ModbusAddress.Create(address, AddressBase.Zero).Value!,
        AddressBase.Zero,
        interpretation,
        interval: null,
        isObserved: true);
}
