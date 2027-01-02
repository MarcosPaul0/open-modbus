using OpenModbus.Application.Alerts;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Alerts;

public sealed class AlertEngineTests : AlertTestBase
{
    private readonly Variable _pump = Coil("Pump");
    private readonly AlertRule _alert;

    public AlertEngineTests() => _alert = Alert("Pump on", ToTrue(_pump));

    [Fact(DisplayName = "ALERT-20 a coil that goes true, stays true, goes false and goes true again adds exactly two events")]
    public async Task TriggersOncePerOccurrence()
    {
        Open(Of(Grouping.Default, _pump) with { Alerts = [_alert] });

        await GiveAsync(_pump, false);
        Assert.Empty(Alerts.Events);
        await GiveNextAsync(_pump, true);
        await GiveNextAsync(_pump, true);
        Assert.Single(Alerts.Events);
        await GiveNextAsync(_pump, false);
        await GiveNextAsync(_pump, true);

        Assert.Equal(["Pump on", "Pump on"], Triggered);
        Assert.Equal(Second * 3, Alerts.Events[0].At - Alerts.Events[1].At);
    }

    [Fact(DisplayName = "ALERT-21 ALERT-60 a first reading that already meets the condition triggers, with the moment, the names and the value")]
    public async Task TriggersAtFirstReading()
    {
        Open(Of(Grouping.Default, _pump) with { Alerts = [_alert] });

        await GiveAsync(_pump, true);

        var alert = Assert.Single(Alerts.Events);
        Assert.Equal((Time.GetUtcNow(), "Pump on", "Boiler"), (alert.At, alert.Alert, alert.Connection));
        var cause = Assert.IsType<AlertCause.Conditions>(alert.Cause);
        Assert.Equal(
            new ConditionSnapshot("Pump", new Comparison.OfState(ComparisonKind.ChangesToTrue), new VariableValue.Flag(true), null, true),
            Assert.Single(Assert.Single(cause.Groups).Conditions));
    }

    [Fact(DisplayName = "ALERT-28 ALERT-60 conditions of variables read in different requests use the last value of each, and the event has the moment of the newest")]
    public async Task JoinsRequests()
    {
        var valve = Coil("Valve", 9);
        Open(Of(Ungrouped, _pump, valve) with { Alerts = [Alert("Both", ToTrue(_pump), ToTrue(valve))] });

        await GiveAsync(_pump, true);
        Assert.Empty(Alerts.Events);
        Time.Advance(TimeSpan.FromMilliseconds(300));
        await GiveAsync(valve, true);

        var alert = Assert.Single(Alerts.Events);
        Assert.Equal(Time.GetUtcNow(), alert.At);
        Assert.Equal(["Pump", "Valve"], Assert.Single(((AlertCause.Conditions)alert.Cause).Groups).Conditions.Select(condition => condition.Variable));
    }

    [Fact(DisplayName = "ALERT-61 an event keeps the names of its moment after the variable and the alert are renamed and removed")]
    public async Task KeepsNames()
    {
        var connection = Of(Grouping.Default, _pump) with { Alerts = [_alert] };
        Open(connection);
        await GiveAsync(_pump, true);
        var before = Assert.Single(Alerts.Events);

        Engine.Update(connection with { Variables = [Variable("Motor", 0, area: ModbusArea.Coils, id: _pump.Id, interpretation: new Interpretation.State())] });
        Engine.Update(connection with { Alerts = [] });

        Assert.Same(before, Assert.Single(Alerts.Events));
    }

    [Fact(DisplayName = "ALERT-06 a removed alert does not trigger any more, and what it triggered stays")]
    public async Task ForgetsRemovedAlert()
    {
        var connection = Of(Grouping.Default, _pump) with { Alerts = [_alert] };
        Open(connection);
        await GiveAsync(_pump, true);
        await GiveNextAsync(_pump, false);

        Engine.Update(connection.Without(_alert.Id));
        await GiveNextAsync(_pump, true);

        Assert.Single(Alerts.Events);
    }

    [Fact(DisplayName = "ALERT-58 a disabled alert is not evaluated")]
    public async Task SkipsDisabled()
    {
        var disabled = AlertRule.Create(_alert.Id, _alert.Name, _alert.Joined, _alert.Groups, _alert.Timing, isEnabled: false).Value!;
        Open(Of(Grouping.Default, _pump) with { Alerts = [disabled] });

        await GiveAsync(_pump, true);

        Assert.Empty(Alerts.Events);
    }

    [Fact(DisplayName = "ALERT-43 an answer that comes after the user left the connection triggers nothing, and neither does a change")]
    public async Task StopsWithConnection()
    {
        var connection = Of(Grouping.Default, _pump) with { Alerts = [_alert] };
        Open(connection);
        await GiveAsync(_pump, false);

        Engine.Stop();
        await GiveNextAsync(_pump, true);
        Engine.Update(connection);

        Assert.Empty(Alerts.Events);
    }
}
