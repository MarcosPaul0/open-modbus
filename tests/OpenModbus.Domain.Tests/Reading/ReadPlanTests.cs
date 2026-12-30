using System.Diagnostics;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;
using static OpenModbus.Domain.Tests.Reading.PlanSamples;

namespace OpenModbus.Domain.Tests.Reading;

public sealed class ReadPlanTests
{
    private const ModbusArea Registers = ModbusArea.HoldingRegisters;

    [Fact(DisplayName = "PLAN-01 PLAN-06 neighbors of one type of data go in one request, whatever their order, and another type goes in another")]
    public void JoinsNeighbors()
    {
        var plan = ReadPlan.Build([Holding(106), Coil(20), Holding(101, NumberType.Float32), Coil(5), Holding(100), Holding(400, NumberType.Int32)], Grouping.Default, Divisions.None);

        Assert.Equal([(ModbusArea.Coils, 5, 20), (Registers, 100, 106), (Registers, 400, 401)], plan.Ranges());
    }

    [Theory(DisplayName = "PLAN-03 neighbors are joined up to the largest gap and never beyond it")]
    [InlineData(50, 151, 1)]
    [InlineData(50, 152, 2)]
    [InlineData(0, 101, 1)]
    [InlineData(0, 102, 2)]
    [InlineData(125, 224, 1)]
    public void RespectsGap(int gap, int second, int requests) =>
        Assert.Equal(requests, ReadPlan.Build([Holding(100), Holding(second)], Within(gap), Divisions.None).Count);

    [Theory(DisplayName = "PLAN-03 the gap of coils is counted in addresses too")]
    [InlineData(56, 1)]
    [InlineData(57, 2)]
    public void RespectsGapOfBits(int second, int requests) =>
        Assert.Equal(requests, ReadPlan.Build([Coil(5), Coil(second)], Grouping.Default, Divisions.None).Count);

    [Theory(DisplayName = "PLAN-04 a request takes as many addresses as the limit of its type of data and never more")]
    [InlineData(ModbusArea.HoldingRegisters, 125)]
    [InlineData(ModbusArea.InputRegisters, 125)]
    [InlineData(ModbusArea.Coils, 2000)]
    [InlineData(ModbusArea.DiscreteInputs, 2000)]
    [InlineData(ModbusArea.HoldingRegisters, 10)]
    [InlineData(ModbusArea.Coils, 16)]
    public void RespectsLimit(ModbusArea area, int limit)
    {
        Interpretation interpretation = area.IsBits() ? new Interpretation.State() : new Interpretation.Number(NumberType.UInt16);
        var grouping = area.IsBits() ? Within(bits: limit) : Within(registers: limit);

        var plan = ReadPlan.Build([.. Enumerable.Range(0, limit + 1).Select(address => Of(area, address, interpretation))], grouping, Divisions.None);

        Assert.Equal([(area, 0, limit - 1), (area, limit, limit)], plan.Ranges());
    }

    [Fact(DisplayName = "PLAN-05 a value that does not fit in the rest of a request goes whole to the next one")]
    public void KeepsValueWhole()
    {
        var plan = ReadPlan.Build([Text(0, 9), Holding(9, NumberType.Float32)], Within(registers: 10), Divisions.None);

        Assert.Equal([(Registers, 0, 8), (Registers, 9, 10)], plan.Ranges());
    }

    [Fact(DisplayName = "PLAN-08 variables that share or overlap addresses get their own part of the answer")]
    public void GivesOwnItems()
    {
        var (text, word, same, pair) = (Text(10, 4), Holding(11), Holding(11), Holding(13, NumberType.Int32));

        var request = Assert.Single(ReadPlan.Build([word, pair, text, same], Grouping.Default, Divisions.None));

        Assert.Equal((Registers, 10, 14), Shape(request.Range));
        ushort[] answer = [100, 110, 120, 130, 140];
        Assert.Equal([100, 110, 120, 130], request.ItemsOf(text, answer));
        Assert.Equal([110], request.ItemsOf(word, answer));
        Assert.Equal([110], request.ItemsOf(same, answer));
        Assert.Equal([130, 140], request.ItemsOf(pair, answer));
    }

    [Fact(DisplayName = "PLAN-01 PLAN-03 PLAN-04 PLAN-05 PLAN-06 PLAN-08 in 5,000 random configurations every variable is whole in exactly one request, with its own values, within the limits")]
    public void HoldsForRandomConfigurations()
    {
        var random = new Random(5);
        for (var round = 0; round < 5_000; round++)
        {
            var grouping = Within(random.Next(126), random.Next(1, 126), random.Next(1, 2001));
            var variables = PlanSamples.Random(random, grouping.MaxRegisters);

            var plan = ReadPlan.Build(variables, grouping, Divisions.None);

            Assert.Equal(variables.Select(variable => variable.Id.Value).Order(), plan.SelectMany(request => request.Variables).Select(variable => variable.Id.Value).Order());
            foreach (var request in plan)
            {
                var (area, first, last) = Shape(request.Range);
                Assert.InRange(last - first + 1, 1, area.IsBits() ? grouping.MaxBits : grouping.MaxRegisters);

                // Each address holds its own number, so a value cut at the wrong place cannot pass.
                ushort[] answer = [.. Enumerable.Range(first, last - first + 1).Select(address => (ushort)address)];
                var reached = first;
                foreach (var variable in request.Variables)
                {
                    var (own, start, end) = Shape(variable.Range);
                    Assert.Equal(area, own);
                    Assert.Equal(Enumerable.Range(start, end - start + 1).Select(address => (ushort)address), request.ItemsOf(variable, answer));
                    Assert.True(start - reached <= grouping.LargestGap);
                    reached = Math.Max(reached, end + 1);
                }
            }

            foreach (var (left, right) in plan.Zip(plan.Skip(1)).Where(pair => pair.First.Range.Area == pair.Second.Range.Area))
            {
                // Two requests are left apart only when joining the next value would break a rule.
                var (area, first, last) = Shape(left.Range);
                var (_, start, end) = Shape(right.Variables[0].Range);
                Assert.True(start - last - 1 > grouping.LargestGap || Math.Max(last, end) - first + 1 > grouping.LimitOf(area));
            }
        }
    }

    [Fact(DisplayName = "PLAN-07 without grouping each variable has its own request, also when two of them use the same address")]
    public void ReadsOneByOne()
    {
        var grouping = Grouping.Create(isOn: false, 50, 125, 2000).Value!;
        IReadOnlyList<Variable> variables = [Holding(10), Holding(11), Holding(10), Text(10, 3)];

        var plan = ReadPlan.Build(variables, grouping, Divisions.None);

        Assert.All(plan, request => Assert.Single(request.Variables));
        Assert.Equal([(10, 10), (10, 10), (10, 12), (11, 11)], plan.Ranges().Select(range => (range.First, range.Last)).Order());
    }

    [Fact(DisplayName = "PLAN-09 the requests of 10,000 variables are calculated within 100 ms")]
    public void PlansFast()
    {
        var random = new Random(9);
        IReadOnlyList<Variable> variables = [.. Enumerable.Range(0, 10_000).Select(_ => random.Next(2) == 0 ? Holding(random.Next(65_000), NumberType.Float32) : Coil(random.Next(65_000)))];

        // The best of several runs, because another program may take the processor during one of them.
        var best = Enumerable.Range(0, 10).Min(_ =>
        {
            var watch = Stopwatch.StartNew();
            Assert.NotEmpty(ReadPlan.Build(variables, Grouping.Default, Divisions.None));
            return watch.Elapsed;
        });

        Assert.True(best < TimeSpan.FromMilliseconds(100), $"It took {best.TotalMilliseconds} ms.");
    }
}
