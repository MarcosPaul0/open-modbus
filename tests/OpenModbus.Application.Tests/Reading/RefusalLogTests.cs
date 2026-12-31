using OpenModbus.Application.Connections;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class RefusalLogTests : ObserverTestBase
{
    [Fact(DisplayName = "LIVE-62 an exception is in the log when it starts, when its code changes and when it ends, and never with a value")]
    public async Task TellsChanges()
    {
        var level = Variable("Level", 7, addressBase: AddressBase.One);
        Observer.Start(Of(Ungrouped, level));
        ReadOutcome[] answers = [Refusal(2), Refusal(2), Refusal(4), Answer(10), Answer(11), Refusal(4)];
        foreach (var (index, answer) in answers.Index())
        {
            if (index > 0)
            {
                await Time.PassAsync(Second);
            }

            (await Device.NextAsync()).Reply(answer);
        }

        await UntilAsync(() => Log.Entries.Count == 4);
        Assert.Equal([Refused(level, 2), Refused(level, 4), new LogEntry.VariableRecovered(Name, level.Name, level.Range.Area, level.Range.Start), Refused(level, 4)], Log.Entries);
    }

    [Fact(DisplayName = "LIVE-62 a refused variable that starts to read another address is told again, and its old exception does not end")]
    public async Task ForgetsAfterChange()
    {
        var level = Variable("Level", 7);
        Observer.Start(Of(Ungrouped, level));
        (await Device.NextAsync()).Reply(Refusal(2));
        await UntilAsync(() => Log.Entries.Count == 1);

        var moved = Variable("Level", 8, id: level.Id);
        Observer.Update(Of(Ungrouped, moved));
        (await Device.NextAsync()).Reply(Refusal(2));

        await UntilAsync(() => Log.Entries.Count == 2);
        Assert.Equal([Refused(level, 2), Refused(moved, 2)], Log.Entries);
    }

    [Fact(DisplayName = "LIVE-62 a refused group is told only for the variable that the device refuses alone")]
    public async Task TellsOneOfGroup()
    {
        var (level, pump) = (Variable("Level", 7), Variable("Pump", 8));
        Observer.Start(Of(Domain.Reading.Grouping.Default, level, pump));

        foreach (var answer in new ReadOutcome[] { Refusal(2), Answer(1), Refusal(2) })
        {
            (await Device.NextAsync()).Reply(answer);
        }

        await UntilAsync(() => Log.Entries.Count == 1);
        Assert.Equal([Refused(pump, 2)], Log.Entries);
    }

    private static ProfileName Name { get; } = ProfileName.Create("Boiler").Value!;

    private static LogEntry Refused(Variable variable, byte code) => new LogEntry.VariableRefused(Name, variable.Name, variable.Range.Area, variable.Range.Start, code);

    private static ReadOutcome.DeviceException Refusal(byte code) => new(code);

    private static ReadOutcome.Values Answer(ushort value) => new([value]);
}
