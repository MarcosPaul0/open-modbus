using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class VariableObserverTests : ObserverTestBase
{
    [Fact(DisplayName = "VAR-40 each observed variable is read with one request per second, by name, and keeps its last value")]
    public async Task ReadsEverySecond()
    {
        var (level, pump) = (Variable("Level", 7), Variable("Pump", 3));
        Observer.Start(Of(Ungrouped, level, pump, Variable("Quiet", 9, isObserved: false)));

        Assert.Equal(7, await Device.AnswerAsync(70));
        Assert.Equal(3, await Device.AnswerAsync(30));
        await ShowsAsync(level, Value(70));
        await ShowsAsync(pump, Value(30));

        await Time.PassAsync(Second - TimeSpan.FromMilliseconds(1));
        Assert.False(Device.HasRequest);
        Time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(7, await Device.AnswerAsync(71));
        Assert.Equal(3, await Device.AnswerAsync(31));
        await ShowsAsync(level, Value(71));
        await ShowsAsync(pump, Value(31));
    }

    [Fact(DisplayName = "VAR-40 the second counts from the start of the cycle, not from its last answer")]
    public async Task CountsFromStart()
    {
        Observer.Start(Of(Ungrouped, Variable("Level", 7)));
        var request = await Device.NextAsync();
        Time.Advance(TimeSpan.FromMilliseconds(400));
        request.Reply(new ReadOutcome.Values([1]));

        await Time.PassAsync(TimeSpan.FromMilliseconds(600));

        Assert.Equal(7, await Device.AnswerAsync(2));
    }

    [Fact(DisplayName = "VAR-46 a cycle that takes longer than its second reads everything, and the missed ones are discarded")]
    public async Task DiscardsMissedCycles()
    {
        Observer.Start(Of(Ungrouped, Variable("A", 1), Variable("B", 2)));
        var slow = await Device.NextAsync();
        Time.Advance(TimeSpan.FromMilliseconds(3_400));
        slow.Reply(new ReadOutcome.Values([1]));
        Assert.Equal(2, await Device.AnswerAsync(2));

        await Time.PassAsync(TimeSpan.FromMilliseconds(599));
        Assert.False(Device.HasRequest);
        Time.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(1, await Device.AnswerAsync(1));
        Assert.Equal(2, await Device.AnswerAsync(2));
        await Time.PassAsync(TimeSpan.FromMilliseconds(999));
        Assert.False(Device.HasRequest);
    }

    [Fact(DisplayName = "VAR-40 a variable that is saved while nothing is observed starts to be read")]
    public async Task StartsWithFirstVariable()
    {
        Observer.Start(Of(Ungrouped));
        var level = Variable("Level", 7);

        Observer.Update(Of(Ungrouped, level));

        Assert.Equal(7, await Device.AnswerAsync(5));
        await ShowsAsync(level, Value(5));
    }

    [Fact(DisplayName = "VAR-06 VAR-07 a variable that is no longer observed is not read and has no value, and waits for a new one when it is observed again")]
    public async Task StopsAndStartsOne()
    {
        var (level, pump) = (Variable("Level", 7), Variable("Pump", 3));
        Observer.Start(Of(Ungrouped, level, pump));
        await Device.AnswerAsync(70);
        await Device.AnswerAsync(30);
        await ShowsAsync(pump, Value(30));

        Observer.Update(Of(Ungrouped, level.WithObserved(false), pump));
        Assert.Null(Observer.ReadingOf(level.Id));
        Assert.Equal(Value(30), Observer.ReadingOf(pump.Id));
        await Time.PassAsync(Second);
        Assert.Equal(3, await Device.AnswerAsync(31));

        Observer.Update(Of(Ungrouped, level, pump));
        Assert.Null(Observer.ReadingOf(level.Id));
        Assert.Equal(7, await Device.AnswerAsync(71));
        await ShowsAsync(level, Value(71));
    }

    [Theory(DisplayName = "VAR-43 a change of the address, the type of data, the interpretation or the scale removes the value, and the answer to an earlier request is ignored, also when the change was undone")]
    [InlineData(8, ModbusArea.HoldingRegisters, false)]
    [InlineData(7, ModbusArea.InputRegisters, false)]
    [InlineData(8, ModbusArea.HoldingRegisters, true)]
    [InlineData(7, ModbusArea.HoldingRegisters, false, NumberType.Int16)]
    [InlineData(7, ModbusArea.HoldingRegisters, false, NumberType.UInt16, 2)]
    public async Task IgnoresEarlierAnswer(int address, ModbusArea area, bool isUndone, NumberType type = NumberType.UInt16, int scale = 1)
    {
        var level = Variable("Level", 7);
        var changed = Variable("Level", address, area: area, id: level.Id, interpretation: new Interpretation.Number(type, Conversion: Conversion.Create(scale, 0).Value));
        Observer.Start(Of(Ungrouped, level));
        await Device.AnswerAsync(70);
        await ShowsAsync(level, Value(70));
        await Time.PassAsync(Second);
        var earlier = await Device.NextAsync();

        Observer.Update(Of(Ungrouped, changed));
        Assert.Null(Observer.ReadingOf(level.Id));
        if (isUndone)
        {
            Observer.Update(Of(Ungrouped, level));
        }

        earlier.Reply(new ReadOutcome.Values([71]));
        var next = await Device.NextAsync();
        Assert.Null(Observer.ReadingOf(level.Id));
        Assert.Equal(isUndone ? level.Range : changed.Range, next.Range);
        next.Reply(new ReadOutcome.Values([80]));
        await ShowsAsync(level, Value(80 * scale));
    }

    [Fact(DisplayName = "VAR-43 another name, base, unit or number of decimals keeps the value")]
    public async Task KeepsValue()
    {
        var level = Variable("Level", 7);
        Observer.Start(Of(Ungrouped, level));
        await Device.AnswerAsync(70);
        await ShowsAsync(level, Value(70));

        Observer.Update(Of(Ungrouped, Variable("Height", 7, id: level.Id, addressBase: AddressBase.One, interpretation: new Interpretation.Number(NumberType.UInt16, Display: NumberDisplay.Create(2, "m").Value))));

        Assert.Equal(Value(70), Observer.ReadingOf(level.Id));
    }

    [Fact(DisplayName = "VAR-45 an exception stays on its own variable, the connection stays open, and every variable is read again in the next cycle")]
    public async Task IsolatesException()
    {
        var (bad, good) = (Variable("Bad", 7), Variable("Good", 3));
        Observer.Start(Of(Ungrouped, bad, good));
        (await Device.NextAsync()).Reply(new ReadOutcome.DeviceException(2));
        await Device.AnswerAsync(30);

        await ShowsAsync(bad, new VariableReading.Refused(2));
        await ShowsAsync(good, Value(30));
        Assert.True(Session.IsConnected);
        await Time.PassAsync(Second);
        Assert.Equal(7, await Device.AnswerAsync(70));
        Assert.Equal(3, await Device.AnswerAsync(31));
        await ShowsAsync(bad, Value(70));
        await ShowsAsync(good, Value(31));
    }

    [Fact(DisplayName = "VAR-47 VAR-48 a drop marks the last values, names the variable and stops the reading, which resumes when the connection opens again")]
    public async Task SurvivesDrop()
    {
        var (level, pump) = (Variable("Level", 7), Variable("Pump", 3));
        Observer.Start(Of(Ungrouped, level, pump));
        await Device.AnswerAsync(70);
        await Device.AnswerAsync(30);
        await ShowsAsync(pump, Value(30));
        await Time.PassAsync(Second);
        await Device.AnswerAsync(71);

        (await Device.NextAsync()).Reply(new ReadOutcome.Failed(ConnectionFailure.ResponseTimeout));
        await ShowsAsync(level, Value(71, isStale: true));
        await ShowsAsync(pump, Value(30, isStale: true));
        await UntilAsync(() => Observer.DroppedBy is not null);

        Assert.Equal((pump, ConnectionFailure.ResponseTimeout), (Assert.Single(Observer.DroppedBy!.Variables), Session.Drop));
        Time.Advance(10 * Second);
        Assert.False(Device.HasRequest);

        await Session.ConnectAsync(Settings, Token);
        Assert.Null(Observer.DroppedBy);
        Assert.Equal(7, await Device.AnswerAsync(72));
        await ShowsAsync(level, Value(72));
        Assert.Equal(Value(30, isStale: true), Observer.ReadingOf(pump.Id));
        Assert.Equal(3, await Device.AnswerAsync(32));
        await ShowsAsync(pump, Value(32));
    }

    [Fact(DisplayName = "VAR-44 stopping ends the pending request, forgets every value and sends nothing more")]
    public async Task Stops()
    {
        var level = Variable("Level", 7);
        Observer.Start(Of(Ungrouped, level));
        await Device.AnswerAsync(5);
        await ShowsAsync(level, Value(5));
        await Time.PassAsync(Second);
        await Device.NextAsync();

        await Observer.StopAsync();

        Assert.Null(Observer.ReadingOf(level.Id));
        await Session.ConnectAsync(Settings, Token);
        Time.Advance(Second);
        Assert.False(Device.HasRequest);

        Observer.Start(Of(Ungrouped, level));
        Assert.Null(Observer.ReadingOf(level.Id));
    }
}
