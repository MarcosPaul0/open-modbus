using OpenModbus.Application.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class IntervalTests : ObserverTestBase
{
    private const ModbusArea Registers = ModbusArea.HoldingRegisters;

    [Fact(DisplayName = "PLAN-02 PLAN-20 PLAN-22 the seven variables of the example need exactly three requests in every cycle, and the slow one changes only every 5 s")]
    public async Task ReadsExample()
    {
        var slow = Variable("Slow", 103, interval: 5000);
        Observer.Start(Of(
            Grouping.Default,
            Variable("A", 100),
            Variable("B", 101, interpretation: new Interpretation.Number(NumberType.Float32)),
            Variable("C", 106),
            slow,
            Variable("D", 400, interpretation: new Interpretation.Number(NumberType.Int32)),
            Variable("E", 5, area: ModbusArea.Coils, interpretation: new Interpretation.State()),
            Variable("F", 20, area: ModbusArea.Coils, interpretation: new Interpretation.State())));

        for (ushort second = 0; second <= 10; second++)
        {
            await ReplyAsync((ModbusArea.Coils, 5, 16), new ushort[16]);
            await ReplyAsync((Registers, 100, 7), 0, 0, 0, second, 0, 0, second);
            await ReplyAsync((Registers, 400, 2), 0, 0);

            // The clock moves only when nothing else is asked in this cycle.
            await Time.PassAsync(Second);
            Assert.Equal(Value(second / 5 * 5), Observer.ReadingOf(slow.Id));
        }
    }

    [Fact(DisplayName = "PLAN-12 PLAN-20 a variable without an interval follows the connection, and one with its own does not")]
    public async Task FollowsConnection()
    {
        Observer.Start(Every(300, Variable("Blank", 1), Variable("Own", 500, interval: 200)));
        Assert.Equal(1, await Device.AnswerAsync(1));
        Assert.Equal(500, await Device.AnswerAsync(1));

        List<(int Time, int Address)> asked = [];
        for (var time = 100; time <= 600; time += 100)
        {
            await Time.PassAsync(TimeSpan.FromMilliseconds(100));
            foreach (var address in time switch { 200 or 400 => new[] { 500 }, 300 => [1], 600 => [1, 500], _ => [] })
            {
                asked.Add((time, await Device.AnswerAsync(1)));
                Assert.Equal((time, address), asked[^1]);
            }
        }

        Assert.False(Device.HasRequest);
    }

    [Fact(DisplayName = "PLAN-21 a variable that starts to be observed is read at once, and then together with the others")]
    public async Task ReadsNewAtOnce()
    {
        var level = Variable("Level", 7);
        Observer.Start(Of(Grouping.Default, level));
        await Device.AnswerAsync(70);
        await Time.PassAsync(TimeSpan.FromMilliseconds(400));

        Observer.Update(Of(Grouping.Default, level, Variable("Pump", 8)));

        await ReplyAsync((Registers, 8, 1), 80);
        await Time.PassAsync(TimeSpan.FromMilliseconds(600));
        await ReplyAsync((Registers, 7, 2), 71, 81);
    }

    [Theory(DisplayName = "PLAN-23 another interval keeps the value and holds from its next multiple on, without another connection")]
    [InlineData(5000, 500, 1500)]
    [InlineData(1000, 5000, 5000)]
    public async Task ChangesInterval(int before, int after, int next)
    {
        var level = Variable("Level", 7, interval: before);
        Observer.Start(Of(Grouping.Default, level));
        await Device.AnswerAsync(70);
        await ShowsAsync(level, Value(70));
        await Time.PassAsync(TimeSpan.FromMilliseconds(before == 1000 ? 900 : 1100));
        var now = before == 1000 ? 900 : 1100;

        Observer.Update(Of(Grouping.Default, Variable("Level", 7, id: level.Id, interval: after)));

        Assert.Equal(Value(70), Observer.ReadingOf(level.Id));
        await Time.PassAsync(TimeSpan.FromMilliseconds(next - now - 1));
        Assert.False(Device.HasRequest);
        await Time.PassAsync(TimeSpan.FromMilliseconds(1));
        Assert.Equal(7, await Device.AnswerAsync(71));
        await ShowsAsync(level, Value(71));
    }

    [Fact(DisplayName = "PLAN-24 on a device too slow for the intervals everything that is due is read once before anything is read again")]
    public async Task ReadsEverythingOnSlowDevice()
    {
        Observer.Start(Every(100, Variable("A", 1), Variable("B", 500), Variable("Slow", 900, interval: 2000)));

        // Each answer takes 300 ms, so the two fast ones alone would keep the device busy for ever.
        List<int> asked = [];
        for (var request = 0; request < 15; request++)
        {
            var next = await Device.NextAsync();
            asked.Add(next.Address);
            Time.Advance(TimeSpan.FromMilliseconds(300));
            next.Reply(new ReadOutcome.Values([1]));
            if (request is 2 or 4 or 9 or 11)
            {
                // The missed cycles are gone: the next one starts at a multiple that is still to come.
                await Time.PassAsync(TimeSpan.FromMilliseconds(100));
            }
        }

        Assert.Equal([1, 500, 900, 1, 500, 1, 500, 900, 1, 500, 1, 500, 1, 500, 900], asked);
    }

    [Fact(DisplayName = "PLAN-20 the multiples count from the opening of the connection, for all variables")]
    public async Task CountsFromOpening()
    {
        Observer.Start(Of(Grouping.Default, Variable("Fast", 7), Variable("Slow", 8, interval: 3000)));
        await ReplyAsync((Registers, 7, 2), 1, 1);
        await Time.PassAsync(TimeSpan.FromMilliseconds(700));

        await Session.ConnectAsync(Settings, Token);

        await ReplyAsync((Registers, 7, 2), 2, 2);
        await Time.PassAsync(TimeSpan.FromMilliseconds(999));
        Assert.False(Device.HasRequest);
        await Time.PassAsync(TimeSpan.FromMilliseconds(1));
        await ReplyAsync((Registers, 7, 1), 3);
        await Time.PassAsync(Second);
        await ReplyAsync((Registers, 7, 1), 4);
        await Time.PassAsync(Second);
        await ReplyAsync((Registers, 7, 2), 5, 5);
    }

    private static Domain.Connections.ConnectionProfile Every(int milliseconds, params Variable[] variables) =>
        Of(Grouping.Default, variables) with { Reading = new(ReadInterval.Create(milliseconds).Value!, Grouping.Default) };
}
