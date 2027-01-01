using OpenModbus.Application.Alerts;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Tests.Reading;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Alerts;

/// <summary>The engine over an observation whose answers and clock the test gives.</summary>
public abstract class AlertTestBase : ObserverTestBase
{
    private int _evaluated;

    protected AlertTestBase()
    {
        Engine = new(Session, Observer, Alerts, Time);

        // After the engine heard of it, because it listens for longer.
        Observer.StatusesChanged += (_, answered) => Interlocked.Add(ref _evaluated, answered is null ? 0 : 1);
    }

    protected SessionAlerts Alerts { get; } = new();

    protected AlertEngine Engine { get; }

    /// <summary>The names of what triggered, the newest first.</summary>
    protected IEnumerable<string?> Triggered => Alerts.Events.Select(alert => alert.Alert);

    protected static Variable Coil(string name, int address = 0) => Variable(name, address, area: ModbusArea.Coils, interpretation: new Interpretation.State());

    protected static AlertCondition ToTrue(Variable variable) => new(variable.Id, new Comparison.OfState(ComparisonKind.ChangesToTrue));

    protected static AlertRule Alert(string name, params AlertCondition[] conditions) => Alert(name, AlertTiming.None, conditions);

    protected static AlertRule Alert(string name, AlertTiming timing, params AlertCondition[] conditions) =>
        AlertRule.Create(AlertId.New(), AlertName.Create(name).Value!, Joining.All, [new(Joining.All, conditions)], timing, isEnabled: true).Value!;

    /// <summary>Opens a connection from the list, as the application does.</summary>
    protected void Open(ConnectionProfile connection)
    {
        Engine.Start(connection);
        Observer.Start(connection);
    }

    /// <summary>Answers one coil, and waits until the answer was evaluated.</summary>
    protected async Task GiveAsync(Variable coil, bool isOn)
    {
        var before = Volatile.Read(ref _evaluated);
        await ReplyAsync((ModbusArea.Coils, coil.Range.Start.Value, 1), new ReadOutcome.Values([(ushort)(isOn ? 1 : 0)]));
        await UntilAsync(() => Volatile.Read(ref _evaluated) > before && Observer.ReadingOf(coil.Id) is not Application.Reading.VariableReading.Value { IsStale: true });
        Assert.Equal(new Application.Reading.VariableReading.Value(new VariableValue.Flag(isOn), IsStale: false), Observer.ReadingOf(coil.Id));
    }

    /// <summary>Loses the connection at the next request.</summary>
    protected async Task DropAsync()
    {
        await Time.PassAsync(Second);
        (await Device.NextAsync()).Reply(new ReadOutcome.Failed(ConnectionFailure.ResponseTimeout));
        await UntilAsync(() => Observer.DroppedBy is not null);
    }

    /// <summary>Lets the interval of the connection pass, and answers one coil.</summary>
    protected async Task GiveNextAsync(Variable coil, bool isOn)
    {
        await Time.PassAsync(Second);
        await GiveAsync(coil, isOn);
    }
}
