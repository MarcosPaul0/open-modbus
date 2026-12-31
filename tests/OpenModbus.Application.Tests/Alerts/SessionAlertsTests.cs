using OpenModbus.Application.Alerts;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Alerts;

public sealed class SessionAlertsTests : AlertTestBase
{
    [Fact(DisplayName = "ALERT-62 the list keeps the last 1000 events, the newest first")]
    public void KeepsLast()
    {
        foreach (var number in Enumerable.Range(1, 1002))
        {
            Alerts.Add(Event(number));
        }

        Assert.Equal(Enumerable.Range(3, 1000).Reverse().Select(number => $"{number}"), Triggered);
    }

    [Fact(DisplayName = "ALERT-66 ALERT-67 only what called the user while the list was not on screen counts as not seen, and opening it ends the count")]
    public void CountsUnseen()
    {
        var changes = 0;
        Alerts.Changed += (_, _) => changes++;
        foreach (var delivery in Enum.GetValues<Delivery>())
        {
            Alerts.Add(Event(1, delivery));
        }

        Assert.Equal((Enum.GetValues<Delivery>().Length, 1), (changes, Alerts.Unseen));

        Alerts.Watch(true);
        Assert.Equal(0, Alerts.Unseen);
        Alerts.Add(Event(2));
        Assert.Equal(0, Alerts.Unseen);

        Alerts.Watch(false);
        Alerts.Add(Event(3));
        Assert.Equal(1, Alerts.Unseen);
        Alerts.Clear();
        Assert.Equal(0, Alerts.Unseen);
    }

    [Fact(DisplayName = "ALERT-63 clearing the list keeps the state of each alert, so an active one does not trigger again")]
    public async Task Clears()
    {
        var pump = Coil("Pump");
        var alert = Alert("Pump on", ToTrue(pump));
        Open(Of(Ungrouped, pump) with { Alerts = [alert] });
        await GiveAsync(pump, true);
        Assert.Single(Alerts.Events);

        Alerts.Clear();
        await GiveNextAsync(pump, true);

        Assert.Empty(Alerts.Events);
        Assert.Equal(AlertState.Active, Engine.StateOf(alert.Id));
    }

    [Fact(DisplayName = "ALERT-60 each condition tells whether it was true, or that nobody knew")]
    public async Task TellsResults()
    {
        var (pump, valve, fan) = (Coil("Pump"), Coil("Valve", 9), Coil("Fan", 20));
        var alert = AlertRule.Create(AlertId.New(), AlertName.Create("Any").Value!, Joining.Any, [new(Joining.Any, [ToTrue(pump), ToTrue(valve), ToTrue(fan)])], AlertTiming.None, isEnabled: true).Value!;
        Open(Of(Ungrouped, pump, valve, fan) with { Alerts = [alert] });
        Observer.Pause(fan.Id);
        await GiveAsync(pump, false);
        await GiveAsync(valve, true);

        var conditions = Assert.Single(((AlertCause.Conditions)Assert.Single(Alerts.Events).Cause).Groups).Conditions;
        Assert.Equal(
            [("Pump", new VariableValue.Flag(false), false), ("Valve", new VariableValue.Flag(true), true), ("Fan", null, null)],
            conditions.Select(condition => (condition.Variable, (VariableValue.Flag?)condition.Value, condition.IsTrue)));
    }

    [Fact(DisplayName = "ALERT-60 a condition without a current value keeps the unit of its limit")]
    public async Task KeepsUnit()
    {
        var display = NumberDisplay.Create(1, "°C").Value!;
        var (pump, level) = (Coil("Pump"), Variable("Level", 20, isObserved: false, interpretation: new Interpretation.Number(NumberType.UInt16, Display: display)));
        var hot = new AlertCondition(level.Id, Comparison.Create(ComparisonKind.Greater, 80, null, 0).Value!);
        var alert = AlertRule.Create(AlertId.New(), AlertName.Create("Any").Value!, Joining.All, [new(Joining.Any, [ToTrue(pump), hot])], AlertTiming.None, isEnabled: true).Value!;
        Open(Of(Ungrouped, pump, level) with { Alerts = [alert] });
        await GiveAsync(pump, true);

        var conditions = Assert.Single(((AlertCause.Conditions)Assert.Single(Alerts.Events).Cause).Groups).Conditions;
        Assert.Equal(new ConditionSnapshot("Level", hot.Comparison, null, display, null), conditions[1]);
    }

    private static AlertEvent Event(int number, Delivery delivery = Delivery.Notified) =>
        new(DateTimeOffset.UnixEpoch, $"{number}", "Boiler", delivery, new AlertCause.Conditions(Joining.All, []));
}
