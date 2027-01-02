using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using static OpenModbus.Domain.Tests.Reading.PlanSamples;

namespace OpenModbus.Domain.Tests.Reading;

public sealed class DivisionsTests
{
    private const ModbusArea Registers = ModbusArea.HoldingRegisters;

    [Fact(DisplayName = "PLAN-30 a request is divided in two halves that ask only for their own addresses")]
    public void DividesInHalf()
    {
        var request = Assert.Single(Plan([Holding(100), Holding(110), Holding(120, NumberType.Float32), Holding(130)]));

        var (left, right) = request.Halves()!.Value;

        Assert.Equal([(Registers, 100, 110), (Registers, 120, 130)], new[] { left, right }.Ranges());
        Assert.Equal([100, 110], left.Variables.Select(variable => variable.Range.Start.Value));
        Assert.Equal([120, 130], right.Variables.Select(variable => variable.Range.Start.Value));
    }

    [Fact(DisplayName = "PLAN-30 variables with the same addresses are never divided, and variables that overlap are")]
    public void DividesByRange()
    {
        Assert.Null(Assert.Single(Plan([Holding(100), Holding(100)])).Halves());

        var (left, right) = Assert.Single(Plan([Holding(100), Holding(100), Holding(100, NumberType.Float32)])).Halves()!.Value;
        Assert.Equal([(Registers, 100, 100), (Registers, 100, 101)], new[] { left, right }.Ranges());
        Assert.Equal(2, left.Variables.Count);
    }

    [Fact(DisplayName = "PLAN-31 the plan joins nothing across a division and still joins each side, also when only some of the variables are due")]
    public void KeepsApart()
    {
        var (a, b, c, d) = (Holding(100), Holding(110), Holding(120), Holding(130));
        var divisions = Divisions.None.With(c.Range);

        Assert.Equal([(Registers, 100, 110), (Registers, 120, 130)], ReadPlan.Build([a, b, c, d], Grouping.Default, divisions).Ranges());
        Assert.Equal([(Registers, 100, 100), (Registers, 130, 130)], ReadPlan.Build([a, d], Grouping.Default, divisions).Ranges());
        Assert.Equal([(Registers, 120, 130)], ReadPlan.Build([c, d], Grouping.Default, divisions).Ranges());
    }

    [Fact(DisplayName = "PLAN-31 a division of one type of data does not separate the same addresses of another")]
    public void KeepsAreasApart()
    {
        var number = new Interpretation.Number(NumberType.UInt16);

        var plan = ReadPlan.Build([Of(ModbusArea.InputRegisters, 100, number), Of(ModbusArea.InputRegisters, 120, number)], Grouping.Default, Divisions.None.With(Holding(110).Range));

        Assert.Equal([(ModbusArea.InputRegisters, 100, 120)], plan.Ranges());
    }

    [Fact(DisplayName = "PLAN-30 PLAN-31 PLAN-33 in 1,000 random devices every cycle refuses only the variables with an invalid address, and the refusals of groups end")]
    public void IsolatesInRandomDevices()
    {
        var random = new Random(31);
        for (var round = 0; round < 1_000; round++)
        {
            var variables = PlanSamples.Random(random, 125);
            var invalid = Enumerable.Range(0, random.Next(1, 40)).Select(_ => random.Next(1_500)).ToHashSet();
            var expected = variables.Where(variable => Refuses(invalid, variable.Range)).Select(variable => variable.Id.Value).Order().ToList();
            var (divisions, divided, cycles) = (Divisions.None, true, 0);
            while (divided)
            {
                (var refused, var after, divided) = ReadOnce(variables, invalid, divisions);

                Assert.Equal(expected, refused.Select(variable => variable.Id.Value).Order());

                // Each cycle that divides remembers at least one more place, and there is one between two variables at most.
                Assert.True(++cycles <= variables.Count);
                divisions = after;
            }
        }
    }

    /// <summary>One cycle on a device that refuses every range with an invalid address.</summary>
    private static (IReadOnlyList<Variable> Refused, Divisions Divisions, bool Divided) ReadOnce(IReadOnlyList<Variable> variables, HashSet<int> invalid, Divisions divisions)
    {
        var (after, refused) = (divisions, new List<Variable>());
        var requests = new Stack<PlannedRequest>(ReadPlan.Build(variables, Grouping.Default, divisions));
        while (requests.TryPop(out var request))
        {
            if (!Refuses(invalid, request.Range))
            {
                continue;
            }

            if (request.Halves() is not var (left, right))
            {
                refused.AddRange(request.Variables);
                continue;
            }

            after = after.With(right.Variables[0].Range);
            requests.Push(right);
            requests.Push(left);
        }

        return (refused, after, after != divisions);
    }

    private static bool Refuses(HashSet<int> invalid, ReadRange range) => Enumerable.Range(range.Start.Value, range.Quantity).Any(invalid.Contains);

    private static IReadOnlyList<PlannedRequest> Plan(IReadOnlyList<Variable> variables) => ReadPlan.Build(variables, Grouping.Default, Divisions.None);
}
