using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Tests.Reading;

namespace OpenModbus.Domain.Tests.Connections;

public sealed class ConnectionProfileTests
{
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

    private static ConnectionProfile Limited(int registers) => new(
        ProfileId.New(),
        ProfileName.Create("Boiler").Value!,
        new(new(ServerHost.Create("plc.local").Value!, TcpPort.Create(502).Value!), UnitId.Create(1).Value!, ResponseTimeout.Create(1000).Value!))
    {
        Reading = ReadingOptions.Default with { Grouping = PlanSamples.Within(registers: registers) },
    };
}
