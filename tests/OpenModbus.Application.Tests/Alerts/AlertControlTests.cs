using OpenModbus.Application.Alerts;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Application.Tests.Configuration;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Alerts;

/// <summary>What the user sees of an alert and does to it without its form.</summary>
public sealed class AlertControlTests : AlertTestBase
{
    private readonly Variable _pump = Coil("Pump");
    private readonly AlertRule _alert;
    private readonly ConnectionProfile _connection;

    public AlertControlTests()
    {
        _alert = Alert("Pump on", ToTrue(_pump));
        _connection = Of(Ungrouped, _pump) with { Alerts = [_alert] };
    }

    [Fact(DisplayName = "ALERT-51 the engine tells the state of each alert after each answer, and of the communication")]
    public async Task TellsStates()
    {
        var disabled = Alert("Disabled", ToTrue(_pump)).WithEnabled(false);
        var changes = 0;
        Engine.Changed += (_, _) => Interlocked.Increment(ref changes);
        Open(_connection with { Alerts = [_alert, disabled] });
        Assert.Equal((AlertState.Waiting, AlertState.Disabled, AlertState.Normal), States());

        await GiveAsync(_pump, true);
        Assert.Equal((AlertState.Active, AlertState.Disabled, AlertState.Normal), States());
        var before = changes;
        await GiveNextAsync(_pump, false);
        Assert.Equal((AlertState.Normal, AlertState.Disabled, AlertState.Normal), States());
        Assert.True(changes > before);

        await DropAsync();
        Assert.Equal((AlertState.Normal, AlertState.Disabled, AlertState.Active), States());
        Engine.Stop();
        Assert.Equal((AlertState.Disabled, AlertState.Disabled, AlertState.Disabled), States());

        (AlertState, AlertState, AlertState) States() => (Engine.StateOf(_alert.Id), Engine.StateOf(disabled.Id), Engine.CommunicationState);
    }

    [Fact(DisplayName = "ALERT-52 an alert tells which of its variables has no current value and why, and a disabled one tells none")]
    public async Task TellsUnavailable()
    {
        var (valve, fan) = (Coil("Valve", 9), Variable("Fan", 20, isObserved: false, area: ModbusArea.Coils, interpretation: new Interpretation.State()));
        var alert = Alert("All", ToTrue(_pump), ToTrue(valve), ToTrue(fan));
        var connection = _connection with { Variables = [_pump, valve, fan], Alerts = [alert] };
        Open(connection);
        Assert.Equal([("Pump", Unavailability.Waiting), ("Valve", Unavailability.Waiting), ("Fan", Unavailability.NotObserved)], Reasons());

        await GiveAsync(_pump, true);
        await ReplyAsync((ModbusArea.Coils, 9, 1), new ReadOutcome.DeviceException(2));
        await UntilAsync(() => Observer.ReadingOf(valve.Id) is VariableReading.Refused);
        Assert.Equal([("Valve", Unavailability.Refused), ("Fan", Unavailability.NotObserved)], Reasons());

        await DropAsync();
        Observer.Pause(valve.Id);
        Assert.Equal([("Pump", Unavailability.OutOfDate), ("Valve", Unavailability.Paused), ("Fan", Unavailability.NotObserved)], Reasons());

        Engine.Update(connection with { Alerts = [alert.WithEnabled(false)] });
        Assert.Equal(new AlertStatus(AlertState.Disabled, []), Engine.StatusOf(alert.Id));

        IEnumerable<(string, Unavailability)> Reasons() => Engine.StatusOf(alert.Id).Unavailable.Select(variable => (variable.Name, variable.Reason));
    }

    [Fact(DisplayName = "ALERT-54 ALERT-55 ALERT-57 a silenced alert is evaluated and listed, its events do not count for the time between notifications, and the end of the silence triggers nothing")]
    public async Task Silences()
    {
        var spaced = AlertRule.Create(_alert.Id, _alert.Name, _alert.Joined, _alert.Groups, AlertTiming.Create(0, 60).Value!, isEnabled: true).Value!;
        var silenced = spaced.WithSilence(Time.GetUtcNow() + (3 * Second));
        Open(_connection with { Alerts = [silenced] });
        await GiveAsync(_pump, false);
        await GiveNextAsync(_pump, true);
        await GiveNextAsync(_pump, true);
        await GiveNextAsync(_pump, true);
        Assert.Equal([Delivery.Silenced], Alerts.Events.Select(alert => alert.Delivery));

        await GiveNextAsync(_pump, false);
        await GiveNextAsync(_pump, true);
        Assert.Equal([Delivery.Notified, Delivery.Silenced], Alerts.Events.Select(alert => alert.Delivery));
    }

    [Fact(DisplayName = "ALERT-27 ALERT-55 silencing an active alert, and ending it, neither triggers it nor forgets that it did")]
    public async Task KeepsStateOverSilence()
    {
        Open(_connection);
        await GiveAsync(_pump, true);

        Engine.Update(_connection with { Alerts = [_alert.WithSilence(Time.GetUtcNow() + Second)] });
        Assert.Equal(AlertState.Active, Engine.StateOf(_alert.Id));
        Engine.Update(_connection);
        await GiveNextAsync(_pump, true);

        Assert.Single(Alerts.Events);
        await GiveNextAsync(_pump, false);
        await GiveNextAsync(_pump, true);
        Assert.Equal([Delivery.Notified, Delivery.Notified], Alerts.Events.Select(alert => alert.Delivery));
    }

    [Fact(DisplayName = "ALERT-54 a silenced communication alert lists its loss as silenced, and goes on with it when the silence ends")]
    public async Task SilencesCommunication()
    {
        var silenced = _connection with { Communication = CommunicationAlert.Default with { SilencedUntil = Time.GetUtcNow() + (10 * Second) } };
        Open(silenced);
        await GiveAsync(_pump, false);
        await DropAsync();
        Engine.Update(_connection);
        await Session.ConnectAsync(Settings, Token);
        await GiveAsync(_pump, false);

        Assert.Equal([Delivery.Notified, Delivery.Silenced], Alerts.Events.Select(alert => alert.Delivery));
    }

    [Theory(DisplayName = "ALERT-54 ALERT-55 a silence of each length is stored with its end, for an alert and for the communication, and can be ended")]
    [InlineData(SilencePeriod.FifteenMinutes, 15)]
    [InlineData(SilencePeriod.OneHour, 60)]
    [InlineData(SilencePeriod.EightHours, 480)]
    [InlineData(SilencePeriod.OneDay, 1440)]
    public async Task StoresSilence(SilencePeriod period, int minutes)
    {
        var store = new FakeStore(new LoadOutcome.Loaded([_connection], null));
        using var workspace = await LoadAsync(store);
        var silence = new SilenceAlert(workspace, Time);
        var until = Time.GetUtcNow() + TimeSpan.FromMinutes(minutes);

        Assert.IsType<SaveAlertOutcome.Saved>(await silence.ExecuteAsync(_connection.Id, _alert.Id, period));
        Assert.IsType<SaveAlertOutcome.Saved>(await silence.ExecuteAsync(_connection.Id, null, period));
        Assert.Equal((until, until), (workspace.Profiles[0].Alerts[0].SilencedUntil, workspace.Profiles[0].Communication.SilencedUntil));
        Assert.Equal((until, until), (Assert.Single(store.Changes[0].PutAlerts).Alert.SilencedUntil, Assert.Single(store.Changes[1].PutCommunication).Alert.SilencedUntil));

        // A change in the form does not know the silence, and leaves it.
        await new SaveAlert(workspace).ExecuteAsync(_connection.Id, _alert.WithEnabled(false), isNew: false);
        await new SaveCommunicationAlert(workspace).ExecuteAsync(_connection.Id, CommunicationAlert.Default with { News = CommunicationNews.Loss });
        Assert.Equal((until, until), (workspace.Profiles[0].Alerts[0].SilencedUntil, workspace.Profiles[0].Communication.SilencedUntil));

        await silence.ExecuteAsync(_connection.Id, _alert.Id, null);
        await silence.ExecuteAsync(_connection.Id, null, null);
        Assert.Equal((null, null), (workspace.Profiles[0].Alerts[0].SilencedUntil, workspace.Profiles[0].Communication.SilencedUntil));
        Assert.IsType<SaveAlertOutcome.Gone>(await silence.ExecuteAsync(_connection.Id, AlertId.New(), period));
    }

    [Fact(DisplayName = "ALERT-53 Observe stores every variable in one change, and the others stay as they are")]
    public async Task ObservesAll()
    {
        Variable[] variables = [Off("A", 1), Off("B", 2), Off("C", 3)];
        var store = new FakeStore(new LoadOutcome.Loaded([_connection with { Variables = variables, Alerts = [] }], null));
        using var workspace = await LoadAsync(store);

        await new ObserveVariables(workspace).ExecuteAsync(_connection.Id, [variables[0].Id, variables[2].Id]);

        Assert.Equal([variables[0].Id, variables[2].Id], Assert.Single(store.Changes).PutVariables.Select(owned => owned.Variable.Id));
        Assert.Equal([true, false, true], workspace.Profiles[0].Variables.Select(variable => variable.IsObserved));

        static Variable Off(string name, int address) => Variable(name, address, isObserved: false);
    }

    [Fact(DisplayName = "ALERT-76 an alert, a silence, a removal or an observation that cannot be stored changes nothing")]
    public async Task KeepsWhatWasStored()
    {
        var store = new FakeStore(new LoadOutcome.Loaded([_connection], null), StorageFailure.DiskFull);
        using var workspace = await LoadAsync(store);

        SaveAlertOutcome[] outcomes =
        [
            await new SaveAlert(workspace).ExecuteAsync(_connection.Id, _alert.WithEnabled(false), isNew: false),
            await new RemoveAlert(workspace).ExecuteAsync(_connection.Id, _alert.Id),
            await new SilenceAlert(workspace, Time).ExecuteAsync(_connection.Id, _alert.Id, SilencePeriod.OneHour),
            await new SaveCommunicationAlert(workspace).ExecuteAsync(_connection.Id, CommunicationAlert.Default with { IsEnabled = false }),
            await new ObserveVariables(workspace).ExecuteAsync(_connection.Id, [_pump.Id]),
        ];

        Assert.All(outcomes, outcome => Assert.Equal(new SaveAlertOutcome.Failed(StorageFailure.DiskFull), outcome));
        Assert.Equal(_connection, Assert.Single(workspace.Profiles));
    }

    private async Task<Workspace> LoadAsync(FakeStore store)
    {
        var workspace = new Workspace(store, Log);
        await new LoadConfiguration(workspace, store, Log).ExecuteAsync(Token);
        return workspace;
    }
}
