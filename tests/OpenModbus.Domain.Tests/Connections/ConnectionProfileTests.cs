using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Tests.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Tests.Connections;

public sealed class ConnectionProfileTests
{
    [Fact(DisplayName = "ALERT-72 a copy has equal alerts on its own variables, with IDs of their own and without any silence")]
    public void CopiesAlerts()
    {
        var (low, high) = (PlanSamples.Coil(1), PlanSamples.Coil(2));
        var toTrue = new Comparison.OfState(ComparisonKind.ChangesToTrue);
        var alert = AlertRule.Create(
            AlertId.New(),
            AlertName.Create("Both").Value!,
            Joining.Any,
            [new(Joining.All, [new(high.Id, toTrue), new(low.Id, toTrue)]), new(Joining.Any, [new(high.Id, toTrue)])],
            AlertTiming.Create(1, 2).Value!,
            isEnabled: false).Value!;
        var communication = new CommunicationAlert(CommunicationNews.Loss, alert.Timing, IsEnabled: false);
        var profile = Limited(10) with
        {
            Variables = [low, high],
            Alerts = [alert.WithSilence(DateTimeOffset.UnixEpoch)],
            Communication = communication with { SilencedUntil = DateTimeOffset.UnixEpoch },
        };

        var copy = profile.Copy(ProfileName.Create("Copy").Value!);

        var copied = Assert.Single(copy.Alerts);
        Assert.NotEqual(alert.Id, copied.Id);
        Assert.Equal((alert.Name, alert.Joined, alert.Timing, alert.IsEnabled, null), (copied.Name, copied.Joined, copied.Timing, copied.IsEnabled, copied.SilencedUntil));
        Assert.Equal([new(Joining.All, [new(copy.Variables[1].Id, toTrue), new(copy.Variables[0].Id, toTrue)]), new(Joining.Any, [new(copy.Variables[1].Id, toTrue)])], copied.Groups);
        Assert.Equal(communication, copy.Communication);
    }

    [Fact(DisplayName = "PLAN-45 a connection takes a variable up to its limit and refuses a larger one, also in place of a smaller one")]
    public void RefusesLargerVariable()
    {
        var profile = Limited(10);
        var fits = PlanSamples.Text(0, 10);

        Assert.Equal([fits], profile.With(fits).Value!.Variables);
        Assert.Equal(InputError.LargerThanLimit, profile.With(PlanSamples.Text(0, 11)).Error);
    }

    [Fact(DisplayName = "PLAN-44 the first variable by name that does not fit in a limit is found, observed or not")]
    public void FindsLargerVariable()
    {
        var (small, large, larger) = (PlanSamples.Text(1, 10), PlanSamples.Text(2, 11).WithObserved(false), PlanSamples.Text(3, 20));
        var profile = Limited(125) with { Variables = [larger, large, small] };

        Assert.Equal(large, profile.LargerThan(PlanSamples.Within(registers: 10)));
        Assert.Equal(larger, profile.LargerThan(PlanSamples.Within(registers: 11)));
        Assert.Null(profile.LargerThan(PlanSamples.Within(registers: 20)));
    }

    [Fact(DisplayName = "PLAN-61 a connection refuses a new variable that reads the same addresses in the same way, whatever its name, unit or interval")]
    public void RefusesTwin()
    {
        var stored = Named("Level", PlanSamples.Holding(7));
        var profile = Limited(125).With(stored).Value!;

        Assert.Equal(InputError.SameVariable, profile.With(Named("Other", PlanSamples.Holding(7), interval: 5000)).Error);
        Assert.Equal(stored, profile.TwinOf(Named("Other", PlanSamples.Holding(7))));
        Assert.True(profile.With(Named("Other", PlanSamples.Holding(8))).IsValid);
        Assert.True(profile.With(Named("Other", PlanSamples.Holding(7, NumberType.Int16))).IsValid);
        Assert.True(profile.With(Named("Other", PlanSamples.Of(ModbusArea.InputRegisters, 7, new Interpretation.Number(NumberType.UInt16)))).IsValid);
        Assert.True(profile.With(Named("Other", PlanSamples.Of(ModbusArea.HoldingRegisters, 7, new Interpretation.Bit(BitNumber.Create(0).Value!)))).IsValid);
    }

    [Fact(DisplayName = "PLAN-61 a variable cannot be changed into an equal one, and equal ones that are stored already can still be changed")]
    public void ChecksChangedVariable()
    {
        var (level, pump) = (Named("Level", PlanSamples.Holding(7)), Named("Pump", PlanSamples.Holding(8)));
        var profile = Limited(125) with { Variables = [level, pump] };
        Assert.Equal(InputError.SameVariable, profile.With(Named("Pump", PlanSamples.Holding(7), id: pump.Id)).Error);

        var twins = Limited(125) with { Variables = [level, Named("Twin", PlanSamples.Holding(7))] };
        Assert.True(twins.With(level.WithObserved(false)).IsValid);
        Assert.True(twins.With(Named("Renamed", PlanSamples.Holding(7), id: level.Id)).IsValid);
    }

    [Fact(DisplayName = "PLAN-60 an address is observed by every observed variable whose value takes it, in its own area only")]
    public void FindsObserved()
    {
        var (wide, first, off) = (Named("Wide", PlanSamples.Holding(6, NumberType.Float32)), Named("First", PlanSamples.Holding(7)), Named("Off", PlanSamples.Holding(9)).WithObserved(false));
        var profile = Limited(125) with { Variables = [wide, first, off] };

        Assert.Equal([], At(5));
        Assert.Equal(["Wide"], At(6));
        Assert.Equal(["First", "Wide"], At(7));
        Assert.Equal([], At(8));
        Assert.Equal([], At(9));
        Assert.Empty(profile.ObservedAt(ModbusArea.InputRegisters, ModbusAddress.Create(7, AddressBase.Zero).Value!));

        IEnumerable<string> At(int address) => profile.ObservedAt(ModbusArea.HoldingRegisters, ModbusAddress.Create(address, AddressBase.Zero).Value!).Select(variable => variable.Name.Value);
    }

    private static Variable Named(string name, Variable like, int? interval = null, VariableId? id = null) => Variable.Create(
        id ?? VariableId.New(),
        VariableName.Create(name).Value!,
        like.Description,
        like.Range.Area,
        like.Range.Start,
        like.Base,
        like.Interpretation,
        interval is { } own ? ReadInterval.Create(own).Value : null,
        like.IsObserved).Value!;

    private static ConnectionProfile Limited(int registers) => new(
        ProfileId.New(),
        ProfileName.Create("Boiler").Value!,
        new TcpSettings(new(ServerHost.Create("plc.local").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!))
    {
        Reading = ReadingOptions.Default with { Grouping = PlanSamples.Within(registers: registers) },
    };
}
