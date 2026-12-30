using OpenModbus.Domain.Reading;

namespace OpenModbus.Domain.Tests.Reading;

public sealed class EstimatedLoadTests
{
    [Fact(DisplayName = "LIVE-51 the load adds the mean time over the interval of each request, so three of 40 ms every 1000 ms give 12%")]
    public void Adds()
    {
        Assert.Equal(0.12m, Of(40, 1000, 1000, 1000).Share);
        Assert.Equal(12, Of(40, 1000, 1000, 1000).Percent);
        Assert.Equal(0.408m, Of(40, 100, 5000).Share);
        Assert.Equal(0m, Of(40).Share);
    }

    [Theory(DisplayName = "LIVE-53 LIVE-54 the load is fine up to 80%, may be late up to 100%, and is impossible above that")]
    [InlineData(0, LoadLevel.Fine)]
    [InlineData(800, LoadLevel.Fine)]
    [InlineData(801, LoadLevel.MayBeLate)]
    [InlineData(1000, LoadLevel.MayBeLate)]
    [InlineData(1001, LoadLevel.Impossible)]
    [InlineData(60_000, LoadLevel.Impossible)]
    public void HasLevels(int milliseconds, LoadLevel level) => Assert.Equal(level, Of(milliseconds, 1000).Level);

    private static EstimatedLoad Of(int milliseconds, params int[] intervals) =>
        EstimatedLoad.Of(intervals.Select(interval => ReadInterval.Create(interval).Value!), TimeSpan.FromMilliseconds(milliseconds));
}
