using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class PauseTests : ObserverTestBase
{
    private const ModbusArea Registers = ModbusArea.HoldingRegisters;

    [Fact(DisplayName = "LIVE-20 a paused variable is not read, and keeps its value and its time while the others go on")]
    public async Task StopsReadingOne()
    {
        var (level, pump) = (Variable("Level", 1), Variable("Pump", 2));
        Observer.Start(Of(Grouping.Default, level, pump));
        await ReplyAsync((Registers, 1, 2), 10, 20);
        await ShowsAsync(level, Value(10));
        var before = Observer.StatusOf(level.Id);

        Observer.Pause(level.Id);
        for (ushort cycle = 21; cycle <= 23; cycle++)
        {
            await Time.PassAsync(Second);
            await ReplyAsync((Registers, 2, 1), cycle);
            await ShowsAsync(pump, Value(cycle));
        }

        Assert.Equal(before with { IsPaused = true }, Observer.StatusOf(level.Id));
        Assert.False(Observer.StatusOf(pump.Id).IsPaused);
    }

    [Fact(DisplayName = "LIVE-20 an answer that was pending when the variable was paused is ignored, and what was left of the cycle does not ask for it")]
    public async Task IgnoresPendingAnswer()
    {
        var (level, pump, valve) = (Variable("Level", 1), Variable("Pump", 2), Variable("Valve", 3));
        Observer.Start(Of(Ungrouped, level, pump, valve));
        var pending = await Device.NextAsync();
        Observer.Pause(level.Id);
        Observer.Pause(pump.Id);

        pending.Reply(new ReadOutcome.Values([10]));

        await ReplyAsync((Registers, 3, 1), 30);
        await ShowsAsync(valve, Value(30));
        Assert.Equal(new VariableStatus(null, null, IsPaused: true), Observer.StatusOf(level.Id));
        Assert.Equal(new VariableStatus(null, null, IsPaused: true), Observer.StatusOf(pump.Id));
    }

    [Fact(DisplayName = "LIVE-21 a resumed variable is read at once, is out of date until the answer, and then follows its interval")]
    public async Task ReadsAtOnce()
    {
        var level = Variable("Level", 1);
        Observer.Start(Of(Grouping.Default, level));
        await Device.AnswerAsync(10);
        await ShowsAsync(level, Value(10));
        Observer.Pause(level.Id);
        Time.Advance(TimeSpan.FromMinutes(60.005));
        Assert.False(Device.HasRequest);

        Observer.Resume(level.Id);

        var request = await Device.NextAsync();
        Assert.Equal(Value(10, isStale: true), Observer.ReadingOf(level.Id));
        Assert.False(Observer.StatusOf(level.Id).IsPaused);
        request.Reply(new ReadOutcome.Values([11]));
        await ShowsAsync(level, Value(11));

        // The next multiple of 1 s is 700 ms away.
        await Time.PassAsync(TimeSpan.FromMilliseconds(699));
        Assert.False(Device.HasRequest);
        await Time.PassAsync(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, await Device.AnswerAsync(12));
    }

    [Fact(DisplayName = "LIVE-22 a paused variable that stops being observed loses its value, and is not paused when it is observed again")]
    public async Task ForgetsPause()
    {
        var level = Variable("Level", 1);
        var connection = Of(Grouping.Default, level);
        Observer.Start(connection);
        await Device.AnswerAsync(10);
        await ShowsAsync(level, Value(10));
        Observer.Pause(level.Id);

        Observer.Update(connection with { Variables = [level.WithObserved(false)] });
        Assert.Equal(VariableStatus.Unknown, Observer.StatusOf(level.Id));
        Observer.Update(connection);

        Assert.False(Observer.StatusOf(level.Id).IsPaused);
        Assert.Equal(1, await Device.AnswerAsync(11));
    }

    [Fact(DisplayName = "LIVE-23 LIVE-24 LIVE-25 all are paused and resumed at once, and meanwhile the connection stays open for the reads of the user")]
    public async Task PausesAll()
    {
        var (level, pump) = (Variable("Level", 1), Variable("Pump", 2));
        Observer.Start(Of(Grouping.Default, level, pump));
        await ReplyAsync((Registers, 1, 2), 10, 20);
        await ShowsAsync(pump, Value(20));

        Observer.PauseAll();
        Assert.All([level, pump], variable => Assert.True(Observer.StatusOf(variable.Id).IsPaused));
        Assert.Null(Observer.Summary);
        Time.Advance(TimeSpan.FromHours(1));
        Assert.False(Device.HasRequest);
        Assert.True(Session.IsConnected);
        var read = Session.ReadIfOpenAsync(Variable("Asked", 40).Range, isUser: true, Token);
        await ReplyAsync((Registers, 40, 1), 5);
        Assert.IsType<ReadOutcome.Values>(await read);

        Observer.ResumeAll();
        await ReplyAsync((Registers, 1, 2), 11, 21);
        await ShowsAsync(level, Value(11));
        await ShowsAsync(pump, Value(21));
    }

    [Fact(DisplayName = "LIVE-26 a connection that is opened afterwards has no paused variable")]
    public async Task StartsWithoutPause()
    {
        var level = Variable("Level", 1);
        Observer.Start(Of(Grouping.Default, level));
        await Device.AnswerAsync(10);
        await ShowsAsync(level, Value(10));
        Observer.PauseAll();
        await Observer.StopAsync();

        Observer.Start(Of(Grouping.Default, level));

        Assert.False(Observer.StatusOf(level.Id).IsPaused);
        Assert.Equal(1, await Device.AnswerAsync(11));
    }

    [Fact(DisplayName = "LIVE-27 a paused variable that reads something else loses its value and stays paused, and a new one is read")]
    public async Task KeepsPauseAfterChange()
    {
        var level = Variable("Level", 1);
        var connection = Of(Grouping.Default, level);
        Observer.Start(connection);
        await Device.AnswerAsync(10);
        await ShowsAsync(level, Value(10));
        Observer.PauseAll();
        var added = Variable("Pump", 2);

        Observer.Update(connection with { Variables = [Variable("Level", 5, id: level.Id), added] });

        await ReplyAsync((Registers, 2, 1), 20);
        await ShowsAsync(added, Value(20));
        Assert.Equal(new VariableStatus(null, null, IsPaused: true), Observer.StatusOf(level.Id));
    }

    [Fact(DisplayName = "LIVE-09 LIVE-32 after a drop the paused variable is not read again, and the others are")]
    public async Task StaysPausedAfterDrop()
    {
        var (level, pump) = (Variable("Level", 1), Variable("Pump", 2));
        Observer.Start(Of(Grouping.Default, level, pump));
        await ReplyAsync((Registers, 1, 2), 10, 20);
        await ShowsAsync(pump, Value(20));
        Observer.Pause(level.Id);
        await Time.PassAsync(Second);
        await ReplyAsync((Registers, 2, 1), new ReadOutcome.Failed(ConnectionFailure.ClosedByServer));
        await ShowsAsync(pump, Value(20, isStale: true));

        await Session.ConnectAsync(Settings, Token);

        await ReplyAsync((Registers, 2, 1), 21);
        await ShowsAsync(pump, Value(21));
        Assert.True(Observer.StatusOf(level.Id).IsPaused);
    }
}
