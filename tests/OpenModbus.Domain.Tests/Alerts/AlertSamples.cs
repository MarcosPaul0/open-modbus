using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Tests.Alerts;

/// <summary>Variables, alerts and values with the fewest words.</summary>
internal static class AlertSamples
{
    public static Variable Coil(string name, int address = 0) => Variable(name, address, ModbusArea.Coils, new Interpretation.State());

    public static Variable Register(string name, int address = 0, Interpretation? interpretation = null) =>
        Variable(name, address, ModbusArea.HoldingRegisters, interpretation ?? new Interpretation.Number(NumberType.UInt16));

    public static AlertCondition ToTrue(Variable variable) => new(variable.Id, new Comparison.OfState(ComparisonKind.ChangesToTrue));

    public static AlertCondition ToFalse(Variable variable) => new(variable.Id, new Comparison.OfState(ComparisonKind.ChangesToFalse));

    public static AlertCondition Than(Variable variable, ComparisonKind kind, decimal low, decimal? high = null, decimal hysteresis = 0) =>
        new(variable.Id, Comparison.Create(kind, low, high, hysteresis).Value!);

    public static AlertCondition Changes(Variable variable) => new(variable.Id, new Comparison.OfChange());

    public static CurrentValue Number(decimal number, int? decimals = null) => new(new VariableValue.Exact(number), NumberDisplay.Create(decimals, "").Value);

    public static ConditionGroup All(params AlertCondition[] conditions) => new(Joining.All, conditions);

    public static ConditionGroup Any(params AlertCondition[] conditions) => new(Joining.Any, conditions);

    public static AlertRule Alert(string name, params ConditionGroup[] groups) => Alert(name, Joining.All, groups);

    public static AlertRule Alert(string name, Joining joined, params ConditionGroup[] groups) =>
        AlertRule.Create(AlertId.New(), AlertName.Create(name).Value!, joined, groups, AlertTiming.None, isEnabled: true).Value!;

    public static AlertRule Lasting(int seconds, params ConditionGroup[] groups) =>
        AlertRule.Create(AlertId.New(), AlertName.Create("Lasting").Value!, Joining.All, groups, AlertTiming.Create(seconds, 0).Value!, isEnabled: true).Value!;

    public static CurrentValue Flag(bool isOn) => new(new VariableValue.Flag(isOn), null);

    public static ConnectionProfile Profile(params Variable[] variables) => new(
        ProfileId.New(),
        ProfileName.Create("Boiler").Value!,
        new TcpSettings(new(ServerHost.Create("plc").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!))
    { Variables = variables };

    private static Variable Variable(string name, int address, ModbusArea area, Interpretation interpretation) => Domain.Variables.Variable.Create(
        VariableId.New(),
        VariableName.Create(name).Value!,
        VariableDescription.Create("").Value!,
        area,
        ModbusAddress.Create(address, AddressBase.Zero).Value!,
        AddressBase.Zero,
        interpretation,
        null,
        isObserved: true).Value!;
}
