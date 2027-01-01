using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class StoredAlertsTests : StoreTestBase
{
    private readonly ConnectionProfile _boiler = Profile("Boiler");
    private readonly Variable _pump = Coil("Pump", 1);
    private readonly Variable _valve = Coil("Valve", 2);

    [Fact(DisplayName = "ALERT-70 every alert is the same after reopening, with its groups, conditions, times and whether it is enabled")]
    public async Task KeepsAlerts()
    {
        AlertRule[] alerts =
        [
            Alert("A one", Joining.All, AlertTiming.None, true, new ConditionGroup(Joining.All, [ToTrue(_pump)])),
            Alert("A two", Joining.Any, AlertTiming.None, true, new ConditionGroup(Joining.Any, [new(_pump.Id, new Comparison.OfChange())])),
            Alert("B many", Joining.Any, AlertTiming.Create(10, 86400).Value!, false, new ConditionGroup(Joining.All, [ToTrue(_pump), ToFalse(_valve), ToFalse(_pump)]), new ConditionGroup(Joining.Any, [ToFalse(_valve), ToTrue(_valve)])),
        ];

        await StoreAsync(alerts);

        Assert.Equal(alerts, (await LoadedAsync()).Alerts);
    }

    [Fact(DisplayName = "ALERT-70 every numeric comparison is the same after reopening, with every digit of its limits and hysteresis")]
    public async Task KeepsNumbers()
    {
        var level = Variable("Level", 7);
        AlertCondition Than(ComparisonKind kind, decimal low, decimal? high, decimal hysteresis) => new(level.Id, Comparison.Create(kind, low, high, hysteresis).Value!);
        var alert = Alert("Level", Joining.Any, AlertTiming.None, true, new ConditionGroup(Joining.Any,
        [
            Than(ComparisonKind.Greater, 80.0000000001m, null, 0.1m),
            Than(ComparisonKind.Less, -1E+27m, null, 1E+27m),
            Than(ComparisonKind.Equal, 0, null, 0),
            Than(ComparisonKind.Inside, -0.5m, 0.5m, 3),
            Than(ComparisonKind.Outside, 10, 20, 5),
        ]));
        await StoreAsync();

        Assert.Null(await Open().WriteAsync(new() { PutVariables = [new(_boiler.Id, level)], PutAlerts = [new(_boiler.Id, alert)] }, Token));

        Assert.Equal([alert], (await LoadedAsync()).Alerts);
    }

    [Fact(DisplayName = "ALERT-06 an alert that changes keeps its identity, and no condition of the old one stays")]
    public async Task ReplacesAlert()
    {
        var before = Alert("Before", Joining.Any, AlertTiming.None, true, new ConditionGroup(Joining.All, [ToTrue(_pump), ToTrue(_valve)]), new ConditionGroup(Joining.All, [ToFalse(_pump)]));
        await StoreAsync(before);
        var after = AlertRule.Create(before.Id, AlertName.Create("After").Value!, Joining.All, [new(Joining.All, [ToFalse(_valve)])], AlertTiming.None, isEnabled: true).Value!;

        Assert.Null(await Open().WriteAsync(new() { PutAlerts = [new(_boiler.Id, after)] }, Token));

        Assert.Equal([after], (await LoadedAsync()).Alerts);
        Assert.Equal(1L, Query("SELECT count(*) FROM alert_condition"));
    }

    [Fact(DisplayName = "ALERT-07 a variable and its alerts leave the disk together, or none of them does")]
    public async Task RemovesTogether()
    {
        var (pump, valve) = (Alert("Pump", ToTrue(_pump)), Alert("Valve", ToTrue(_valve)));
        await StoreAsync(pump, valve);

        // As another window that does not know the alert would do.
        Assert.Equal(StorageFailure.Conflict, await Open().WriteAsync(new() { RemovedVariable = _pump.Id }, Token));
        Assert.Equal((2, 2), await CountAsync());

        Assert.Null(await Open().WriteAsync(new() { RemovedVariable = _pump.Id, RemovedAlerts = [pump.Id] }, Token));
        Assert.Equal((1, 1), await CountAsync());
        Assert.Equal(1L, Query("SELECT count(*) FROM alert_condition"));

        async Task<(int Variables, int Alerts)> CountAsync() => await LoadedAsync() is var stored ? (stored.Variables.Count, stored.Alerts.Count) : default;
    }

    [Fact(DisplayName = "ALERT-07 a removed connection takes its alerts from the disk, and no other")]
    public async Task RemovesWithProfile()
    {
        await StoreAsync(Alert("Pump", ToTrue(_pump)));
        var (mill, level) = (Profile("Mill"), Coil("Level", 3));
        await Open().WriteAsync(new() { Put = [mill], PutVariables = [new(mill.Id, level)], PutAlerts = [new(mill.Id, Alert("Pump", ToTrue(level)))] }, Token);

        Assert.Null(await Open().WriteAsync(new() { Removed = _boiler.Id }, Token));

        Assert.Equal("Mill", (await LoadedAsync()).Name.Value);
        Assert.Equal(1L, Query("SELECT count(*) FROM alert"));
        Assert.Equal(1L, Query("SELECT count(*) FROM alert_condition"));
    }

    [Fact(DisplayName = "ALERT-76 a change that another window made impossible is refused, and what is stored stays")]
    public async Task ReportsConflict()
    {
        var alert = Alert("Pump", ToTrue(_pump));
        await StoreAsync(alert);

        // An alert on a variable that is gone, one name twice, and a variable that is a number now.
        Assert.Equal(StorageFailure.Conflict, await Open().WriteAsync(new() { PutAlerts = [new(_boiler.Id, Alert("Gone", ToTrue(Coil("Gone", 9))))] }, Token));
        Assert.Equal(StorageFailure.NameInUse, await Open().WriteAsync(new() { PutAlerts = [new(_boiler.Id, Alert("PUMP", ToTrue(_valve)))] }, Token));
        var number = Domain.Variables.Variable.Create(_pump.Id, _pump.Name, _pump.Description, ModbusArea.HoldingRegisters, _pump.Range.Start, _pump.Base, new Interpretation.Number(NumberType.UInt16), null, isObserved: true).Value!;
        Assert.Equal(StorageFailure.Conflict, await Open().WriteAsync(new() { PutVariables = [new(_boiler.Id, number)] }, Token));

        var stored = await LoadedAsync();
        Assert.Equal([alert], stored.Alerts);
        Assert.Contains(_pump, stored.Variables);
    }

    [Fact(DisplayName = "ALERT-56 a silence ends at the same moment after reopening, whatever the zone in which it was made, and can be ended")]
    public async Task KeepsSilence()
    {
        var until = new DateTimeOffset(2026, 12, 31, 23, 59, 59, 123, TimeSpan.FromHours(-3)).AddTicks(4567);
        var alert = Alert("Pump", ToTrue(_pump)).WithSilence(until);
        await StoreAsync(alert);
        Assert.Null(await Open().WriteAsync(new() { PutCommunication = [new(_boiler.Id, CommunicationAlert.Default with { SilencedUntil = until })] }, Token));
        var stored = await LoadedAsync();
        Assert.Equal(until, Assert.Single(stored.Alerts).SilencedUntil);
        Assert.Equal(until, stored.Communication.SilencedUntil);

        Assert.Null(await Open().WriteAsync(new() { PutAlerts = [new(_boiler.Id, alert.WithSilence(null))], PutCommunication = [new(_boiler.Id, CommunicationAlert.Default)] }, Token));
        stored = await LoadedAsync();
        Assert.Null(Assert.Single(stored.Alerts).SilencedUntil);
        Assert.Null(stored.Communication.SilencedUntil);
    }

    [Theory(DisplayName = "ALERT-70 PROF-26 a stored alert that makes no sense counts as a damaged configuration, which is put aside")]
    [InlineData("UPDATE alert SET name = ' '")]
    [InlineData("UPDATE alert SET joined_by = 'none'")]
    [InlineData("UPDATE alert SET seconds_in_condition = 86401")]
    [InlineData("UPDATE alert SET seconds_between = -1")]
    [InlineData("UPDATE alert_group SET joined_by = 'xor'")]
    [InlineData("UPDATE alert_condition SET comparison = 'close-to'")]
    [InlineData("UPDATE alert_condition SET comparison = 'greater', low = '80', hysteresis = '0'")]
    [InlineData("UPDATE alert_condition SET comparison = 'greater', hysteresis = '0'")]
    [InlineData("UPDATE alert_condition SET comparison = 'any-change'; INSERT INTO alert_condition SELECT alert_id, 0, 1, variable_id, 'changes-to-true', NULL, NULL, NULL FROM alert_condition")]
    [InlineData("UPDATE alert SET silenced_until = 'tomorrow'")]
    [InlineData("DELETE FROM alert_condition")]
    [InlineData("DELETE FROM alert_group")]
    [InlineData("UPDATE variable SET area = 'holding-registers', interpretation = 'text', registers = 1, swaps_bytes = 0")]
    public async Task RefusesInvalidAlert(string change)
    {
        await StoreAsync(Alert("Pump", ToTrue(_pump)));
        Query(change);

        Assert.IsType<LoadOutcome.Replaced>(await Create().LoadAsync(Token));
    }

    [Theory(DisplayName = "ALERT-40 ALERT-70 the communication alert is the same after reopening, and is the initial one until it is changed")]
    [InlineData(CommunicationNews.Both, 0, 86400, false)]
    [InlineData(CommunicationNews.Loss, 10, 0, true)]
    [InlineData(CommunicationNews.Return, 86400, 60, true)]
    public async Task KeepsCommunication(CommunicationNews news, int lasting, int between, bool isEnabled)
    {
        await StoreAsync();
        Assert.Equal(CommunicationAlert.Default, (await LoadedAsync()).Communication);

        var alert = new CommunicationAlert(news, AlertTiming.Create(lasting, between).Value!, isEnabled);
        Assert.Null(await Open().WriteAsync(new() { PutCommunication = [new(_boiler.Id, CommunicationAlert.Default)] }, Token));
        Assert.Null(await Open().WriteAsync(new() { PutCommunication = [new(_boiler.Id, alert)] }, Token));

        Assert.Equal(alert, (await LoadedAsync()).Communication);
        Assert.Equal(StorageFailure.Conflict, await Open().WriteAsync(new() { PutCommunication = [new(ProfileId.New(), alert)] }, Token));
    }

    [Theory(DisplayName = "ALERT-70 PROF-26 a stored communication alert that makes no sense counts as a damaged configuration")]
    [InlineData("news = 'none'")]
    [InlineData("seconds_between = 86401")]
    public async Task RefusesInvalidCommunication(string change)
    {
        await StoreAsync();
        Assert.Null(await Open().WriteAsync(new() { PutCommunication = [new(_boiler.Id, CommunicationAlert.Default)] }, Token));
        Query($"UPDATE communication_alert SET {change}");

        Assert.IsType<LoadOutcome.Replaced>(await Create().LoadAsync(Token));
    }

    private async Task StoreAsync(params AlertRule[] alerts) => Assert.Null(await Open().WriteAsync(
        new() { Put = [_boiler], PutVariables = [new(_boiler.Id, _pump), new(_boiler.Id, _valve)], PutAlerts = [.. alerts.Select(alert => new OwnedAlert(_boiler.Id, alert))] },
        Token));

    private async Task<ConnectionProfile> LoadedAsync() => Assert.Single(Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token)).Profiles);

    private static Variable Coil(string name, int address) => Variable(name, address, area: ModbusArea.Coils, interpretation: new Interpretation.State());

    private static AlertCondition ToTrue(Variable variable) => new(variable.Id, new Comparison.OfState(ComparisonKind.ChangesToTrue));

    private static AlertCondition ToFalse(Variable variable) => new(variable.Id, new Comparison.OfState(ComparisonKind.ChangesToFalse));

    private static AlertRule Alert(string name, AlertCondition condition) => Alert(name, Joining.All, AlertTiming.None, true, new ConditionGroup(Joining.All, [condition]));

    private static AlertRule Alert(string name, Joining joined, AlertTiming timing, bool isEnabled, params ConditionGroup[] groups) =>
        AlertRule.Create(AlertId.New(), AlertName.Create(name).Value!, joined, groups, timing, isEnabled).Value!;
}
