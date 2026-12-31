using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;
using static OpenModbus.Domain.Tests.Alerts.AlertSamples;

namespace OpenModbus.Domain.Tests.Alerts;

public sealed class AlertTimeTests
{
    private static readonly Variable _pump = Coil("Pump");
    private static readonly Variable _level = Register("Level", 7);

    [Fact(DisplayName = "ALERT-30 an alert with 10 s in the condition triggers at the first evaluation in which it was true for that long, and once")]
    public void WaitsForTime()
    {
        var watch = new AlertWatch(Lasting(10, All(ToTrue(_pump))));

        Assert.Equal([false, false, false, true, false, false], Look(watch, (0, false), (1, true), (10.999, true), (11, true), (30, true), (31, false)));
        Assert.Equal([false, false, true], Look(watch, (40, true), (49, true), (55, true)));
    }

    [Fact(DisplayName = "ALERT-31 false or unknown before that time starts the count over")]
    public void StartsCountOver()
    {
        Assert.Equal([false, false, false, false, true], Look(new(Lasting(10, All(ToTrue(_pump)))), (0, true), (5, false), (6, true), (15, true), (16, true)));
        Assert.Equal([false, false, false, false, true], Look(new(Lasting(10, All(ToTrue(_pump)))), (0, true), (5, null), (6, true), (15, true), (16, true)));
    }

    [Fact(DisplayName = "ALERT-30 the time is of the whole alert, also when the condition that is true changes")]
    public void CountsForAlert()
    {
        var watch = new AlertWatch(Lasting(10, Any(ToTrue(_pump), ToFalse(_pump))));

        Assert.Equal([false, false, true], Look(watch, (0, true), (5, false), (10, true)));
    }

    [Fact(DisplayName = "ALERT-30 ALERT-31 any change triggers when the new value remained, and not when the old one or yet another comes back before")]
    public void WaitsForChange()
    {
        Assert.Equal([false, false, false, true, false], LookAt((0, 1), (1, 2), (10, 2), (11, 2), (30, 2)));
        Assert.Equal([false, false, false, false, false, true], LookAt((0, 1), (1, 2), (9, 1), (12, 2), (21, 2), (22, 2)));
        Assert.Equal([false, false, false, false, true], LookAt((0, 1), (1, 2), (9, 3), (11, 3), (19, 3)));
        Assert.Equal([false, false, false, false, true], LookAt((0, 1), (1, 2), (9, null), (12, 2), (22, 2)));

        static List<bool> LookAt(params (double At, int? Value)[] steps)
        {
            var watch = new AlertWatch(Lasting(10, All(Changes(_level))));
            return [.. steps.Select(step => watch.Look(_ => step.Value is { } value ? Number(value) : null, TimeSpan.FromSeconds(step.At)))];
        }
    }

    [Theory(DisplayName = "ALERT-24 ALERT-25 unknown does not trigger, and after it a true result triggers only when it had not triggered or was false since")]
    [InlineData(new[] { 1, -1, 1 }, new[] { true, false, false })]
    [InlineData(new[] { 0, -1, 1 }, new[] { false, false, true })]
    [InlineData(new[] { 1, -1, 0, 1 }, new[] { true, false, false, true })]
    [InlineData(new[] { 1, 0, -1, 1 }, new[] { true, false, false, true })]
    [InlineData(new[] { -1, -1, 1 }, new[] { false, false, true })]
    public void RemembersOverUnknown(int[] values, bool[] expected)
    {
        var watch = new AlertWatch(Alert("Pump", All(ToTrue(_pump))));

        Assert.Equal(expected, Look(watch, [.. values.Select((value, second) => ((double)second, value < 0 ? (bool?)null : value == 1))]));
    }

    [Fact(DisplayName = "ALERT-25 an alert with 10 s in the condition that had triggered does not trigger again after an unknown result")]
    public void RemembersWithTime()
    {
        var watch = new AlertWatch(Lasting(10, All(ToTrue(_pump))));

        Assert.Equal([false, true, false, false, false], Look(watch, (0, true), (10, true), (11, null), (12, true), (40, true)));
    }

    [Fact(DisplayName = "ALERT-25 ALERT-16 the hysteresis goes on after an unknown value")]
    public void RemembersHysteresis()
    {
        var watch = new AlertWatch(Alert("Level", All(Than(_level, ComparisonKind.Greater, 80, hysteresis: 2))));

        Assert.Equal([true, false, false, false], new CurrentValue?[] { Number(81), null, Number(79), Number(81) }.Select(value => watch.Look(_ => value, default)).ToList());
    }

    [Fact(DisplayName = "ALERT-51 an alert waits until its first result and during its minimum time, is active from the trigger until false, and unknown leaves it as it was")]
    public void TellsState()
    {
        var watch = new AlertWatch(Lasting(10, All(ToTrue(_pump))));
        Assert.Equal(AlertState.Waiting, watch.State);

        Assert.Equal(
            [AlertState.Waiting, AlertState.Normal, AlertState.Waiting, AlertState.Waiting, AlertState.Active, AlertState.Active, AlertState.Active, AlertState.Normal],
            StatesOf(watch, (0, null), (1, false), (2, true), (11, true), (12, true), (13, null), (14, true), (15, false)));
    }

    [Fact(DisplayName = "ALERT-51 an alert of any change waits for its first value and during its minimum time, is normal otherwise, and is never active")]
    public void TellsStateOfChange()
    {
        Assert.Equal([AlertState.Waiting, AlertState.Normal, AlertState.Normal], StatesOf(new(Alert("Pump", All(Changes(_pump)))), (0, null), (1, true), (2, false)));
        Assert.Equal(
            [AlertState.Normal, AlertState.Waiting, AlertState.Waiting, AlertState.Normal],
            StatesOf(new(Lasting(10, All(Changes(_pump)))), (0, true), (1, false), (5, null), (6, true)));
    }

    private static List<AlertState> StatesOf(AlertWatch watch, params (double At, bool? Value)[] steps) => [.. steps.Select(step =>
    {
        Look(watch, step);
        return watch.State;
    })];

    private static List<bool> Look(AlertWatch watch, params (double At, bool? Value)[] steps) =>
        [.. steps.Select(step => watch.Look(_ => step.Value is { } value ? Flag(value) : null, TimeSpan.FromSeconds(step.At)))];
}
