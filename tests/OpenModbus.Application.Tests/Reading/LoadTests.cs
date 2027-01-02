using OpenModbus.Application.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Tests.Reading;

public sealed class LoadTests : ObserverTestBase
{
    [Fact(DisplayName = "LIVE-51 LIVE-52 the load is unknown until the first answer, which may be a refusal, and three requests of 40 ms every 1000 ms give 12%")]
    public async Task Estimates()
    {
        Observer.Start(Of(Ungrouped, Variable("A", 1), Variable("B", 2), Variable("C", 3)));
        var first = await Device.NextAsync();
        await UntilAsync(() => Observer.Summary is not null);
        Assert.Null(Observer.Load);

        Time.Advance(TimeSpan.FromMilliseconds(40));
        first.Reply(new ReadOutcome.DeviceException(2));

        await LoadsAsync(0.12m);
        await AnswerInAsync(40);
        await AnswerInAsync(40);
        await LoadsAsync(0.12m);
    }

    [Fact(DisplayName = "LIVE-51 a request counts the shortest interval of the variables that it serves")]
    public async Task UsesShortestInterval()
    {
        Observer.Start(Of(Grouping.Default, Variable("Fast", 1, interval: 200), Variable("Slow", 2, interval: 5000), Variable("Far", 900, interval: 400)));

        await AnswerInAsync(20, 1, 1);

        await LoadsAsync(0.15m);
    }

    [Fact(DisplayName = "LIVE-51 LIVE-52 only the last 100 answers of the open connection count, without the wait for the turn")]
    public async Task ForgetsOldTimes()
    {
        Observer.Start(Of(Grouping.Default, Variable("Level", 1)));
        await AnswerInAsync(500);
        await LoadsAsync(0.5m);
        for (var answer = 2; answer <= 100; answer++)
        {
            await Time.PassAsync(Second);
            await AnswerInAsync(0);
        }

        await LoadsAsync(0.005m);
        await Time.PassAsync(Second);
        await AnswerInAsync(0);
        await LoadsAsync(0m);

        await Session.ConnectAsync(Settings, Token);
        var first = await Device.NextAsync();
        Assert.Null(Observer.Load);
        first.Reply(new ReadOutcome.Values([1]));
        await LoadsAsync(0m);
    }

    [Fact(DisplayName = "LIVE-50 the load follows a pause and is not told while nothing is read")]
    public async Task FollowsPause()
    {
        var (level, pump) = (Variable("Level", 1), Variable("Pump", 500));
        Observer.Start(Of(Grouping.Default, level, pump));
        await AnswerInAsync(100);
        await AnswerInAsync(100);
        await LoadsAsync(0.2m);

        Observer.Pause(level.Id);
        await LoadsAsync(0.1m);
        Observer.PauseAll();
        Assert.Null(Observer.Load);
    }

    [Fact(DisplayName = "LIVE-57 a variable of 100 ms is read in every cycle while 25 slower requests of 50 ms wait for their turn")]
    public async Task KeepsShortInterval()
    {
        const int Fast = 9000;
        var slow = Enumerable.Range(0, 25).Select(index => Variable($"Slow {index}", index * 200, interval: 5000)).ToList();
        Observer.Start(Of(Grouping.Default, [Variable("Fast", Fast, interval: 100), .. slow]));

        // The load is known from the first answer on.
        var start = Time.GetTimestamp();
        List<(double At, int Address)> sent = [(0, await AnswerInAsync(50))];
        await LoadsAsync(0.75m);
        while (Time.GetElapsedTime(start) < TimeSpan.FromSeconds(11))
        {
            if (!await IsAskedAsync())
            {
                await Time.PassAsync(TimeSpan.FromMilliseconds(5));
                continue;
            }

            sent.Add((Time.GetElapsedTime(start).TotalMilliseconds, await AnswerInAsync(50)));
        }

        // The first cycle has the requests that were sent before the load was known.
        var cycles = sent.Where(request => request.Address == Fast).Select(request => (int)(request.At / 100)).ToHashSet();
        Assert.Empty(Enumerable.Range(1, 100).Except(cycles));
        Assert.All(slow, variable => Assert.InRange(sent.Count(request => request.Address == variable.Range.Start.Value), 2, 3));
    }

    [Fact(DisplayName = "LIVE-55 PLAN-24 above 100% nothing is read again before everything that is due, and a change that makes the load worse is accepted")]
    public async Task ReadsAllWhenImpossible()
    {
        Variable[] variables = [Variable("A", 1, interval: 100), Variable("B", 500, interval: 100), Variable("C", 900, interval: 100)];
        Observer.Start(Of(Grouping.Default, variables));
        List<int> asked = [await AnswerInAsync(200)];
        await LoadsAsync(6m);
        asked.AddRange([await AnswerInAsync(200), await AnswerInAsync(200)]);
        Assert.Equal([1, 500, 900], asked);

        Observer.Update(Of(Grouping.Default, [.. variables, Variable("D", 1300, interval: 100)]));

        Assert.Equal(1300, await AnswerInAsync(200));
        await LoadsAsync(8m);
    }

    private async Task LoadsAsync(decimal share) => await UntilAsync(() => Observer.Load?.Share == share);

    /// <summary>Whether a request arrives, or the observation waits for the clock.</summary>
    private async Task<bool> IsAskedAsync()
    {
        while (!Device.HasRequest)
        {
            if (Time.IsAwaited)
            {
                return Device.HasRequest;
            }

            await Task.Yield();
        }

        return true;
    }

    /// <summary>Answers the next request after some time.</summary>
    /// <returns>The address that was asked for.</returns>
    private async Task<int> AnswerInAsync(int milliseconds, params ushort[] values)
    {
        var request = await Device.NextAsync();
        Time.Advance(TimeSpan.FromMilliseconds(milliseconds));
        request.Reply(new ReadOutcome.Values(values.Length > 0 ? values : [1]));
        return request.Address;
    }
}
