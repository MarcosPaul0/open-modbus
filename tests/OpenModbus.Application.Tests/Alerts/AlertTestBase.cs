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
    protected AlertTestBase() => Engine = new(Observer, Alerts);

    protected SessionAlerts Alerts { get; } = new();

    protected AlertEngine Engine { get; }

    /// <summary>The names of what triggered, the newest first.</summary>
    protected IEnumerable<string> Triggered => Alerts.Events.Select(alert => alert.Alert);

    protected static Variable Coil(string name, int address = 0) => Variable(name, address, area: ModbusArea.Coils, interpretation: new Interpretation.State());

    protected static AlertCondition ToTrue(Variable variable) => new(variable.Id, new Comparison.OfState(ComparisonKind.ChangesToTrue));

    protected static AlertRule Alert(string name, params AlertCondition[] conditions) =>
        AlertRule.Create(AlertId.New(), AlertName.Create(name).Value!, Joining.All, [new(Joining.All, conditions)], AlertTiming.None, isEnabled: true).Value!;

    /// <summary>Opens a connection from the list, as the application does.</summary>
    protected void Open(ConnectionProfile connection)
    {
        Engine.Start(connection);
        Observer.Start(connection);
    }

    /// <summary>Answers one coil, and waits until the answer was evaluated.</summary>
    protected async Task GiveAsync(Variable coil, bool isOn)
    {
        await ReplyAsync((ModbusArea.Coils, coil.Range.Start.Value, 1), new ReadOutcome.Values([(ushort)(isOn ? 1 : 0)]));
        await ShowsAsync(coil, new Application.Reading.VariableReading.Value(new VariableValue.Flag(isOn), IsStale: false));
    }

    /// <summary>Lets the interval of the connection pass, and answers one coil.</summary>
    protected async Task GiveNextAsync(Variable coil, bool isOn)
    {
        await Time.PassAsync(Second);
        await GiveAsync(coil, isOn);
    }
}
