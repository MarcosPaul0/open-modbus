using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class RangeReaderTests : ObserverTestBase
{
    private static readonly (ModbusArea, int, int) _asked = (ModbusArea.HoldingRegisters, 50, 1);

    private static ReadRange Range { get; } = ReadRange.Create(ModbusArea.HoldingRegisters, ModbusAddress.Create(50, AddressBase.Zero).Value!, 1).Value!;

    [Fact(DisplayName = "ALERT-79 ALERT-83 the range is read at once and at each interval, and the cycles that a slow device took are skipped")]
    public async Task Repeats()
    {
        await using var answers = Start();
        var next = answers.MoveNextAsync();
        await ReplyAsync(_asked, 1);
        Assert.True(await next);
        AssertValue(1, answers.Current);

        next = answers.MoveNextAsync();
        await Time.PassAsync(Second);
        var slow = await Device.NextAsync();
        Time.Advance(TimeSpan.FromMilliseconds(2300));
        Assert.False(Device.HasRequest);
        slow.Reply(new ReadOutcome.Values([2]));
        Assert.True(await next);

        // At 3.3 seconds, so the next cycle is the one of 4 seconds.
        next = answers.MoveNextAsync();
        await Time.PassAsync(TimeSpan.FromMilliseconds(699));
        Assert.False(Device.HasRequest);
        Time.Advance(TimeSpan.FromMilliseconds(1));
        await ReplyAsync(_asked, 3);
        Assert.True(await next);
        AssertValue(3, answers.Current);
    }

    [Fact(DisplayName = "ALERT-83 an observed variable is read between two requests of a one-off reading that takes longer than its interval")]
    public async Task LetsObservationRead()
    {
        var level = Variable("Level", 1);
        await using var answers = Start();
        var next = answers.MoveNextAsync();
        var first = await Device.NextAsync();
        Observer.Start(Of(Ungrouped, level));
        Time.Advance(TimeSpan.FromMilliseconds(1500));
        first.Reply(new ReadOutcome.Values([1]));
        Assert.True(await next);

        next = answers.MoveNextAsync();
        var observed = await Device.NextAsync();
        Assert.Equal(1, observed.Address);
        Time.Advance(Second);
        observed.Reply(new ReadOutcome.Values([5]));

        await ReplyAsync(_asked, 2);
        Assert.True(await next);
        await ShowsAsync(level, Value(5));
    }

    [Fact(DisplayName = "ALERT-81 a cancelled wait ends the reading without another request")]
    public async Task EndsWhenCancelled()
    {
        using var stop = new CancellationTokenSource();
        await using var answers = Start(stop.Token);
        var next = answers.MoveNextAsync();
        await ReplyAsync(_asked, 1);
        Assert.True(await next);

        next = answers.MoveNextAsync();
        await stop.CancelAsync();

        Assert.False(await next);
        Assert.False(Device.HasRequest);
    }

    [Fact(DisplayName = "ALERT-82 a refusal is the last answer")]
    public async Task EndsAfterRefusal()
    {
        await using var answers = Start();
        var next = answers.MoveNextAsync();
        await ReplyAsync(_asked, new ReadOutcome.DeviceException(2));
        Assert.True(await next);
        Assert.Equal(new ReadOutcome.DeviceException(2), answers.Current);

        Assert.False(await answers.MoveNextAsync());
    }

    [Fact(DisplayName = "ALERT-82 when something else closed the connection the reading ends, and never opens one")]
    public async Task EndsWithoutConnection()
    {
        await using var answers = Start();
        var next = answers.MoveNextAsync();
        await ReplyAsync(_asked, 1);
        Assert.True(await next);
        Session.Disconnect();

        next = answers.MoveNextAsync();
        await Time.PassAsync(Second);

        Assert.False(await next);
        Assert.False(Session.IsConnected);
    }

    private IAsyncEnumerator<ReadOutcome> Start(CancellationToken? token = null) =>
        new RangeReader(Session, Time).ReadAsync(Of(Ungrouped), Range, token ?? Token).GetAsyncEnumerator(Token);

    private static void AssertValue(ushort expected, ReadOutcome outcome) => Assert.Equal([expected], Assert.IsType<ReadOutcome.Values>(outcome).Items);
}
