using OpenModbus.Application.Alerts;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Alerts;

/// <summary>What an alert remembers over drops, pauses and changes, and when it calls the user.</summary>
public sealed class AlertContinuityTests : AlertTestBase
{
    private readonly Variable _pump = Coil("Pump");
    private readonly Variable _valve = Coil("Valve", 9);
    private readonly AlertRule _alert;
    private readonly ConnectionProfile _connection;

    public AlertContinuityTests()
    {
        _alert = Alert("Pump on", ToTrue(_pump));
        _connection = Of(Ungrouped, _pump) with { Alerts = [_alert] };
    }

    [Theory(DisplayName = "ALERT-24 ALERT-25 after a drop, a value that is still true does not trigger again, and one that became true does")]
    [InlineData(true, 1)]
    [InlineData(false, 1)]
    public async Task GoesThroughDrop(bool before, int expected)
    {
        Open(_connection);
        await GiveAsync(_pump, before);
        Assert.Equal(before ? 1 : 0, Triggered.Count(name => name == "Pump on"));

        await DropAsync();
        Assert.Equal(before ? 1 : 0, Triggered.Count(name => name == "Pump on"));
        await Session.ConnectAsync(Settings, Token);
        await GiveAsync(_pump, true);

        Assert.Equal(expected, Triggered.Count(name => name == "Pump on"));
    }

    [Fact(DisplayName = "ALERT-24 ALERT-25 a paused variable triggers nothing, and what was true before the pause does not trigger after it")]
    public async Task GoesThroughPause()
    {
        Open(_connection);
        await GiveAsync(_pump, true);

        Observer.Pause(_pump.Id);
        Observer.Resume(_pump.Id);
        await GiveAsync(_pump, true);
        Assert.Single(Alerts.Events);

        // A value that was pending when the pause came is not evaluated either.
        await GiveNextAsync(_pump, false);
        await Time.PassAsync(Second);
        var pending = await Device.NextAsync();
        Observer.Pause(_pump.Id);
        pending.Reply(new ReadOutcome.Values([1]));
        Observer.Resume(_pump.Id);
        await GiveAsync(_pump, false);
        Assert.Single(Alerts.Events);
    }

    [Fact(DisplayName = "ALERT-24 ALERT-25 an exception triggers nothing and is no false result")]
    public async Task GoesThroughException()
    {
        Open(_connection);
        await GiveAsync(_pump, true);

        await Time.PassAsync(Second);
        await ReplyAsync((ModbusArea.Coils, 0, 1), new ReadOutcome.DeviceException(2));
        await UntilAsync(() => Observer.ReadingOf(_pump.Id) is not VariableReading.Value);
        await GiveNextAsync(_pump, true);

        Assert.Single(Alerts.Events);
    }

    [Fact(DisplayName = "ALERT-26 opening from the list, changing the alert, enabling it and changing what its variable reads evaluate it as if for the first time")]
    public async Task StartsOver()
    {
        Open(_connection);
        await GiveAsync(_pump, true);
        Assert.Single(Alerts.Events);

        // The value is still current, so a new alert triggers at once.
        var changed = Rule(_alert, name: "Changed");
        Engine.Update(_connection with { Alerts = [changed] });
        Assert.Equal(["Changed", "Pump on"], Triggered);

        Engine.Update(_connection with { Alerts = [Rule(_alert, isEnabled: false)] });
        Engine.Update(_connection);
        Assert.Equal(3, Alerts.Events.Count);

        Engine.Update(_connection with { Variables = [Coil(2)] });
        Assert.Equal(3, Alerts.Events.Count);
        await GiveAsync(Coil(2), true);
        Assert.Equal(4, Alerts.Events.Count);

        Engine.Stop();
        await Observer.StopAsync();
        Open(_connection);
        await GiveAsync(_pump, true);
        Assert.Equal(5, Alerts.Events.Count);

        Variable Coil(int address) => Variable("Pump", address, area: ModbusArea.Coils, id: _pump.Id, interpretation: new Interpretation.State());
    }

    [Fact(DisplayName = "ALERT-27 another name of the variable or of the connection, and another alert, leave the alert as it was")]
    public async Task KeepsState()
    {
        Open(_connection);
        await GiveAsync(_pump, true);

        Engine.Update(_connection with { Variables = [Variable("Motor", 0, area: ModbusArea.Coils, id: _pump.Id, interpretation: new Interpretation.State())] });
        Engine.Update(_connection with { Name = ProfileName.Create("Other").Value! });
        Engine.Update(_connection with { Alerts = [_alert, Alert("Never", new AlertCondition(_pump.Id, new Comparison.OfState(ComparisonKind.ChangesToFalse)))] });

        Assert.Equal(["Pump on"], Triggered);
    }

    [Fact(DisplayName = "ALERT-30 ALERT-31 a peak of 1 s creates nothing with 2 s in the condition, and one that remains creates one event")]
    public async Task IgnoresPeak()
    {
        Open(_connection with { Alerts = [Rule(_alert, Timing(2, 0))] });
        await GiveAsync(_pump, true);
        await GiveNextAsync(_pump, true);
        await GiveNextAsync(_pump, false);
        await GiveNextAsync(_pump, true);
        await GiveNextAsync(_pump, true);
        Assert.Empty(Alerts.Events);

        await GiveNextAsync(_pump, true);

        Assert.Equal(Time.GetUtcNow(), Assert.Single(Alerts.Events).At);
    }

    [Fact(DisplayName = "ALERT-32 ALERT-34 a trigger too soon after the last notified one is listed as not notified, and does not move the time")]
    public async Task SpacesNotifications()
    {
        Open(_connection with { Alerts = [Rule(_alert, Timing(0, 4))] });
        await GiveAsync(_pump, true);
        for (var pulse = 0; pulse < 2; pulse++)
        {
            await GiveNextAsync(_pump, false);
            await GiveNextAsync(_pump, true);
        }

        // At 0, 2 and 4 s.
        Assert.Equal([Delivery.Notified, Delivery.TooSoon, Delivery.Notified], Alerts.Events.Select(alert => alert.Delivery));
    }

    [Fact(DisplayName = "ALERT-33 the time between notifications is of each alert, and goes on when the alert starts over")]
    public async Task KeepsTimeBetween()
    {
        var (alert, other) = (Rule(_alert, Timing(0, 60)), Alert("Valve on", Timing(0, 60), ToTrue(_valve)));
        var connection = _connection with { Variables = [_pump, _valve], Alerts = [alert, other] };
        Open(connection);
        await GiveAsync(_pump, true);
        await GiveAsync(_valve, true);
        Assert.Equal([Delivery.Notified, Delivery.Notified], Alerts.Events.Select(alert => alert.Delivery));

        Engine.Update(connection with { Alerts = [Rule(alert, name: "Changed"), other] });

        Assert.Equal(("Changed", Delivery.TooSoon), (Alerts.Events[0].Alert, Alerts.Events[0].Delivery));
    }

    private static AlertTiming Timing(int inCondition, int between) => AlertTiming.Create(inCondition, between).Value!;

    private static AlertRule Rule(AlertRule alert, AlertTiming? timing = null, string? name = null, bool isEnabled = true) =>
        AlertRule.Create(alert.Id, name is null ? alert.Name : AlertName.Create(name).Value!, alert.Joined, alert.Groups, timing ?? alert.Timing, isEnabled).Value!;
}
