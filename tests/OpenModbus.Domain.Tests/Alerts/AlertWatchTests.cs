using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;
using static OpenModbus.Domain.Tests.Alerts.AlertSamples;

namespace OpenModbus.Domain.Tests.Alerts;

public sealed class AlertWatchTests
{
    private static readonly Variable _pump = Coil("Pump");

    [Fact(DisplayName = "ALERT-20 ALERT-14 a coil that goes true, stays true, goes false and goes true again triggers twice")]
    public void TriggersOncePerOccurrence() =>
        Assert.Equal([false, true, false, false, true], Look(ToTrue(_pump), false, true, true, false, true));

    [Fact(DisplayName = "ALERT-14 Changes to false counts while the value is false")]
    public void FollowsFalse() =>
        Assert.Equal([false, true, false, false, true], Look(ToFalse(_pump), true, false, false, true, false));

    [Fact(DisplayName = "ALERT-21 a first value that already meets the condition triggers")]
    public void TriggersAtFirstValue() => Assert.Equal([true], Look(ToTrue(_pump), true));

    [Fact(DisplayName = "ALERT-03 the conditions on one variable see the same value, which is asked for once")]
    public void ReadsOnce()
    {
        var watch = new AlertWatch(Alert("Pump", Any(ToTrue(_pump), ToFalse(_pump))));
        var asked = 0;

        Assert.True(watch.Look(_ => Flag(asked++ == 0)));

        Assert.Equal(1, asked);
        Assert.Equal([true, false], Assert.Single(watch.Results).Select(result => result.IsTrue));
    }

    private static IEnumerable<bool> Look(AlertCondition condition, params bool[] values)
    {
        var watch = new AlertWatch(Alert("Pump", All(condition)));
        return [.. values.Select(value => watch.Look(_ => Flag(value)))];
    }
}
