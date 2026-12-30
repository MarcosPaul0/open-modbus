using OpenModbus.Domain.Reading;

namespace OpenModbus.Domain.Tests.Reading;

public sealed class ReadIntervalTests
{
    [Theory(DisplayName = "PLAN-13 PLAN-14 an interval goes from 100 ms to one hour")]
    [InlineData(99, false)]
    [InlineData(100, true)]
    [InlineData(3_600_000, true)]
    [InlineData(3_600_001, false)]
    [InlineData(-1, false)]
    public void HasLimits(int entered, bool isValid)
    {
        var interval = ReadInterval.Create(entered);

        Assert.Equal(isValid, interval.IsValid);
        Assert.Equal(isValid ? entered : null, interval.Value?.Value);
        Assert.Equal(isValid ? null : InputError.IntervalOutOfRange, interval.Error);
    }

    [Theory(DisplayName = "PLAN-20 PLAN-24 the next reading is at the next multiple of the interval, and what was missed is skipped")]
    [InlineData(1000, 0, 1000)]
    [InlineData(1000, 999.9, 1000)]
    [InlineData(1000, 1000, 2000)]
    [InlineData(1000, 3400, 4000)]
    [InlineData(5000, 1000, 5000)]
    [InlineData(100, 250, 300)]
    public void GivesNextMultiple(int interval, double elapsed, int expected) =>
        Assert.Equal(TimeSpan.FromMilliseconds(expected), ReadInterval.Create(interval).Value!.NextAfter(TimeSpan.FromMilliseconds(elapsed)));
}
