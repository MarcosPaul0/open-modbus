using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class GroupedReadingTests : ObserverTestBase
{
    [Fact(DisplayName = "PLAN-01 PLAN-08 neighbors are read with one request, and each one keeps the value of its own address")]
    public async Task ReadsTogether()
    {
        var (level, pump, input) = (Variable("Level", 7), Variable("Pump", 3), Variable("Speed", 4, area: ModbusArea.InputRegisters));
        Observer.Start(Of(Grouping.Default, level, pump, input));

        await ReplyAsync((ModbusArea.HoldingRegisters, 3, 5), 30, 40, 50, 60, 70);
        await ReplyAsync((ModbusArea.InputRegisters, 4, 1), 90);

        await ShowsAsync(level, Value(70));
        await ShowsAsync(pump, Value(30));
        await ShowsAsync(input, Value(90));
        await Time.PassAsync(Second);
        await ReplyAsync((ModbusArea.HoldingRegisters, 3, 5), 31, 41, 51, 61, 71);
        await ShowsAsync(level, Value(71));
        await ShowsAsync(pump, Value(31));
    }

    [Fact(DisplayName = "PLAN-16 the summary counts what is observed and its requests, follows a change, and is gone when nothing is observed")]
    public async Task Summarizes()
    {
        var (level, pump, far) = (Variable("Level", 7), Variable("Pump", 3), Variable("Far", 500));
        Observer.Start(Of(Grouping.Default, level, pump, far, Variable("Quiet", 900, isObserved: false)));
        await UntilAsync(() => Observer.Summary == new ReadSummary(3, 2));

        Observer.Update(Of(Grouping.Default, level, pump));
        await UntilAsync(() => Observer.Summary == new ReadSummary(2, 1));

        Observer.Update(Of(Grouping.Default, level.WithObserved(false)));
        Assert.Null(Observer.Summary);
    }

    [Fact(DisplayName = "PLAN-25 a read of the user goes right after the pending request, before the next one of the observation, and never beside it")]
    public async Task LetsUserPass()
    {
        Observer.Start(Of(Grouping.Default, Variable("Level", 7), Variable("Far", 500)));
        var pending = await Device.NextAsync();
        var read = Session.ReadIfOpenAsync(Variable("Asked", 40).Range, isUser: true, Token);
        Assert.False(Device.HasRequest);

        pending.Reply(new ReadOutcome.Values([1]));

        await ReplyAsync((ModbusArea.HoldingRegisters, 40, 1), 2);
        Assert.Equal([2], Assert.IsType<ReadOutcome.Values>(await read).Items);
        await ReplyAsync((ModbusArea.HoldingRegisters, 500, 1), 3);
    }

    [Fact(DisplayName = "PLAN-26 the answer of a pending request is ignored for the variable that changed meanwhile and kept for the others")]
    public async Task IgnoresAnswerOfOne()
    {
        var (level, pump) = (Variable("Level", 7), Variable("Pump", 3));
        Observer.Start(Of(Grouping.Default, level, pump));
        var pending = await Device.NextAsync();

        Observer.Update(Of(Grouping.Default, Variable("Level", 6, id: level.Id), pump));
        pending.Reply(new ReadOutcome.Values([30, 0, 0, 60, 70]));

        await ShowsAsync(pump, Value(30));
        await ReplyAsync((ModbusArea.HoldingRegisters, 6, 1), 61);
        await ShowsAsync(level, Value(61));
        Assert.Equal(Value(30), Observer.ReadingOf(pump.Id));
    }

    [Fact(DisplayName = "PLAN-26 what the user changes or removes while a cycle runs is not asked with the old definition")]
    public async Task PlansRestAgain()
    {
        var (level, far, gone) = (Variable("Level", 7), Variable("Far", 500), Variable("Gone", 900));
        Observer.Start(Of(Grouping.Default, level, far, gone));
        var pending = await Device.NextAsync();

        Observer.Update(Of(Grouping.Default, level, Variable("Far", 600, id: far.Id)));
        pending.Reply(new ReadOutcome.Values([70]));

        await ReplyAsync((ModbusArea.HoldingRegisters, 600, 1), 60);
        await ShowsAsync(far, Value(60));
        Assert.Equal(Value(70), Observer.ReadingOf(level.Id));
        Assert.False(Device.HasRequest);
    }

    [Fact(DisplayName = "PLAN-35 a request without an answer drops the connection and is told with every variable that it served")]
    public async Task TellsGroupThatDropped()
    {
        var (level, pump) = (Variable("Level", 7), Variable("Pump", 3));
        Observer.Start(Of(Grouping.Default, level, pump));

        (await Device.NextAsync()).Reply(new ReadOutcome.Failed(ConnectionFailure.ResponseTimeout));

        await UntilAsync(() => Observer.DroppedBy is not null);
        Assert.Equal([pump, level], Observer.DroppedBy!.Variables);
        Assert.Equal((3, 5), (Observer.DroppedBy.Range.Start.Value, Observer.DroppedBy.Range.Quantity));
    }

    [Fact(DisplayName = "PLAN-20 a connection that opens again during a cycle ends it, and everything is read again on the new one")]
    public async Task StartsOverOnNewConnection()
    {
        var (level, far) = (Variable("Level", 7), Variable("Far", 500));
        Observer.Start(Of(Grouping.Default, level, far));
        var pending = await Device.NextAsync();

        // A read of the user replaces a connection that has data that nobody asked for.
        Connection.HasUnexpectedData = true;
        var read = Session.ReadAsync(Settings, Variable("Asked", 40).Range, Token);
        pending.Reply(new ReadOutcome.Values([70]));
        await ReplyAsync((ModbusArea.HoldingRegisters, 40, 1), 1);
        await read;

        // The request that was waiting for its turn is answered by the new connection, and then all of them are sent.
        var addresses = new List<int> { await Device.AnswerAsync(1), await Device.AnswerAsync(2), await Device.AnswerAsync(3) };
        Assert.Contains(7, addresses);
        await ShowsAsync(level, Value(addresses.IndexOf(7) + 1));
    }

    /// <summary>Answers the next request, which must be that one.</summary>
    private async Task ReplyAsync((ModbusArea Area, int First, int Quantity) expected, params ushort[] values)
    {
        var request = await Device.NextAsync();
        Assert.Equal(expected, (request.Range.Area, request.Range.Start.Value, request.Range.Quantity));
        request.Reply(new ReadOutcome.Values(values));
    }
}
