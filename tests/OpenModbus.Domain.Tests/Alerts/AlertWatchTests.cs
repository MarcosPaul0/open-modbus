using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;
using static OpenModbus.Domain.Tests.Alerts.AlertSamples;

namespace OpenModbus.Domain.Tests.Alerts;

public sealed class AlertWatchTests
{
    private static readonly Variable _pump = Coil("Pump");
    private static readonly Variable _valve = Coil("Valve", 1);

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

        Assert.True(watch.Look(_ => Flag(asked++ == 0), default));

        Assert.Equal(1, asked);
        Assert.Equal([true, false], Assert.Single(watch.Results).Select(result => result.IsTrue));
    }

    [Theory(DisplayName = "ALERT-22 AND is true when every condition is and false when one is not, OR is true when one is and false when none is, and both are unknown otherwise")]
    [InlineData(true, true, true, true)]
    [InlineData(true, false, false, true)]
    [InlineData(true, null, null, true)]
    [InlineData(false, false, false, false)]
    [InlineData(false, null, false, null)]
    [InlineData(null, null, null, null)]
    public void Joins(bool? first, bool? second, bool? all, bool? any)
    {
        Assert.All([(first, second), (second, first)], pair =>
        {
            Assert.Equal(all, ResultOf(Alert("All", All(ToTrue(_pump), ToTrue(_valve))), pair));
            Assert.Equal(any, ResultOf(Alert("Any", Any(ToTrue(_pump), ToTrue(_valve))), pair));

            // The same over groups of one condition each.
            Assert.Equal(all, ResultOf(Alert("All", Joining.All, Any(ToTrue(_pump)), Any(ToTrue(_valve))), pair));
            Assert.Equal(any, ResultOf(Alert("Any", Joining.Any, All(ToTrue(_pump)), All(ToTrue(_valve))), pair));
        });

        // True triggers now, false lets a later true trigger again, and unknown does neither.
        static bool? ResultOf(AlertRule alert, (bool? Pump, bool? Valve) values)
        {
            var (fresh, triggered) = (new AlertWatch(alert), new AlertWatch(alert));
            Assert.True(triggered.Look(_ => Flag(true), default));
            var isTrue = fresh.Look(Read, default);
            triggered.Look(Read, default);
            var isFalse = triggered.Look(_ => Flag(true), default);
            Assert.False(isTrue && isFalse);
            return isTrue ? true : isFalse ? false : null;

            CurrentValue? Read(VariableId id) => (id == _pump.Id ? values.Pump : values.Valve) is { } isOn ? Flag(isOn) : null;
        }
    }

    [Theory(DisplayName = "ALERT-22 (A AND B) OR C and (A OR B) AND C each follow their own groups")]
    [InlineData(true, true, false, true, false)]
    [InlineData(true, false, true, true, true)]
    [InlineData(false, false, true, true, false)]
    [InlineData(true, false, false, false, false)]
    [InlineData(false, true, true, true, true)]
    public void FollowsGroups(bool a, bool b, bool c, bool allOrOne, bool anyAndOne)
    {
        var level = Coil("Level", 2);
        CurrentValue Read(VariableId id) => Flag(id == _pump.Id ? a : id == _valve.Id ? b : c);

        Assert.Equal(allOrOne, new AlertWatch(Alert("X", Joining.Any, All(ToTrue(_pump), ToTrue(_valve)), All(ToTrue(level)))).Look(Read, default));
        Assert.Equal(anyAndOne, new AlertWatch(Alert("Y", Joining.All, Any(ToTrue(_pump), ToTrue(_valve)), All(ToTrue(level)))).Look(Read, default));
    }

    [Fact(DisplayName = "ALERT-23 an OR that is true does not trigger again when another condition or group becomes true, only after all are false")]
    public void StaysTriggered()
    {
        foreach (var alert in new[] { Alert("Any", Any(ToTrue(_pump), ToTrue(_valve))), Alert("Groups", Joining.Any, All(ToTrue(_pump)), All(ToTrue(_valve))) })
        {
            var watch = new AlertWatch(alert);
            bool Look(bool pump, bool valve) => watch.Look(id => Flag(id == _pump.Id ? pump : valve), default);

            Assert.Equal([true, false, false, false, true], new[] { Look(true, false), Look(true, true), Look(false, true), Look(false, false), Look(false, true) });
        }
    }

    [Fact(DisplayName = "ALERT-15 any change triggers at each value that is not the one before, and never at the first")]
    public void TellsChanges()
    {
        var level = Register("Level");
        Assert.Equal([false, true, false, true], Look(Changes(_pump), true, false, false, true));

        var watch = new AlertWatch(Alert("Level", All(Changes(level))));
        Assert.Equal([false, false, true, false, false, true], new CurrentValue?[] { Number(1), Number(1.0m), Number(2), null, Number(2), Number(1) }.Select(value => watch.Look(_ => value, default)).ToList());
        Assert.Equal((Number(1), true), (watch.Results[0][0].Value, watch.Results[0][0].IsTrue));
    }

    private static IEnumerable<bool> Look(AlertCondition condition, params bool[] values)
    {
        var watch = new AlertWatch(Alert("Pump", All(condition)));
        return [.. values.Select(value => watch.Look(_ => Flag(value), default))];
    }
}
