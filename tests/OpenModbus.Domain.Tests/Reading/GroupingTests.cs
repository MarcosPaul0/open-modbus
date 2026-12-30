using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Tests.Reading;

public sealed class GroupingTests
{
    [Theory(DisplayName = "PLAN-42 a gap outside 0 to 125, registers outside 1 to 125 and bits outside 1 to 2000 are refused, each with its own reason")]
    [InlineData(0, 1, 1, null)]
    [InlineData(125, 125, 2000, null)]
    [InlineData(-1, 125, 2000, InputError.LargestGapOutOfRange)]
    [InlineData(126, 125, 2000, InputError.LargestGapOutOfRange)]
    [InlineData(50, 0, 2000, InputError.MaxRegistersOutOfRange)]
    [InlineData(50, 126, 2000, InputError.MaxRegistersOutOfRange)]
    [InlineData(50, 125, 0, InputError.MaxBitsOutOfRange)]
    [InlineData(50, 125, 2001, InputError.MaxBitsOutOfRange)]
    public void ChecksLimits(int gap, int registers, int bits, InputError? error)
    {
        var result = Grouping.Create(isOn: true, gap, registers, bits);

        Assert.Equal((error is null, error), (result.IsValid, result.IsValid ? null : result.Error));
    }

    [Fact(DisplayName = "PLAN-41 the default is on, with a gap of 50, 125 registers and 2000 bits")]
    public void HasDefault() =>
        Assert.Equal((true, 50, 125, 2000), (Grouping.Default.IsOn, Grouping.Default.LargestGap, Grouping.Default.MaxRegisters, Grouping.Default.MaxBits));

    [Theory(DisplayName = "PLAN-44 PLAN-45 a value fits up to the limit of its own area, with grouping on or off")]
    [InlineData(true)]
    [InlineData(false)]
    public void AllowsUpToLimit(bool isOn)
    {
        var grouping = Grouping.Create(isOn, 0, maxRegisters: 10, maxBits: 1).Value!;

        Assert.True(grouping.Allows(PlanSamples.Text(0, 10).Range));
        Assert.False(grouping.Allows(PlanSamples.Text(0, 11).Range));
        Assert.True(grouping.Allows(PlanSamples.Coil(0).Range));
        Assert.False(grouping.Allows(ReadRange.Create(ModbusArea.Coils, ModbusAddress.Create(0, AddressBase.Zero).Value!, 2).Value!));
    }
}
