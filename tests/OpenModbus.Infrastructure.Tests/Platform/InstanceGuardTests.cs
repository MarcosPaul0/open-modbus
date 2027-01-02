using System.IO.Pipes;
using Microsoft.Extensions.Time.Testing;
using OpenModbus.Infrastructure.Platform;
using OpenModbus.Infrastructure.Tests.Persistence;

namespace OpenModbus.Infrastructure.Tests.Platform;

public sealed class InstanceGuardTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly CancellationTokenSource _serving = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _serving.Dispose();
        _folder.Dispose();
    }

    [Fact(DisplayName = "BACK-50 only one has the place, each configuration has its own, and it is free again after the one that had it")]
    public void GivesOnePlace()
    {
        using var other = new TemporaryFolder();
        using var first = Create();
        using var second = Create();
        using var elsewhere = new InstanceGuard(new(other.Path), TimeProvider.System);
        var whileTaken = (Second: true, Elsewhere: false);

        Assert.True(OnAnotherThread(() =>
        {
            var hasTaken = first.TryTake();
            whileTaken = (OnAnotherThread(second.TryTake), OnAnotherThread(elsewhere.TryTake));
            return hasTaken;
        }));

        Assert.Equal((false, true), whileTaken);

        // The thread of the first one ended without freeing it, as a process that is killed does.
        Assert.True(OnAnotherThread(second.TryTake));
    }

    [Theory(DisplayName = "BACK-51 the first shows its window before it answers a start by the user, and only answers one by the system")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Answers(bool shows)
    {
        using var guard = Create();
        var shown = 0;
        var serving = guard.ServeAsync(() => Task.FromResult(Interlocked.Increment(ref shown)), _serving.Token);

        Assert.True(await CallAsync(guard, shows));
        Assert.Equal(shows ? 1 : 0, shown);

        // It goes on with the next ones, until its end.
        Assert.True(await CallAsync(guard, shows));
        await _serving.CancelAsync();
        await serving;
        Assert.False(await guard.CallAsync(shows, Token));
    }

    [Fact(DisplayName = "BACK-53 without one that answers a call ends, and tells it")]
    public async Task GivesUp()
    {
        using var guard = Create();
        var serving = guard.ServeAsync(() => new TaskCompletionSource().Task, _serving.Token);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Token);
        limit.CancelAfter(TimeSpan.FromSeconds(1));

        Assert.False(await guard.CallAsync(shows: true, limit.Token));

        await _serving.CancelAsync();
        await serving;
    }

    [Fact(DisplayName = "BACK-50 one that connects and says nothing does not hold the next ones")]
    public async Task DropsSilentOne()
    {
        var time = new FakeTimeProvider();
        using var guard = new InstanceGuard(new(_folder.Path), time);
        var serving = guard.ServeAsync(() => Task.CompletedTask, _serving.Token);
        using var silent = new NamedPipeClientStream(".", guard.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await silent.ConnectAsync(Token);

        // The guard may start to wait at any moment, so the clock goes on until it gives up.
        var dropped = silent.ReadAsync(new byte[1], Token).AsTask();
        while (!dropped.IsCompleted)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            await Task.WhenAny(dropped, Task.Delay(20, Token));
        }

        Assert.Equal(0, await dropped);
        Assert.True(await CallAsync(guard, shows: false, () => time.Advance(TimeSpan.FromSeconds(1))));
        await _serving.CancelAsync();
        await serving;
    }

    private InstanceGuard Create() => new(new(_folder.Path), TimeProvider.System);

    /// <summary>A call gives up soon when the other side is between two callers, and who calls tries again.</summary>
    private static async Task<bool> CallAsync(InstanceGuard guard, bool shows, Action? beforeEach = null)
    {
        for (var tries = 0; tries < 20; tries++)
        {
            beforeEach?.Invoke();
            if (await guard.CallAsync(shows, Token))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The place belongs to a thread, and each process has its own.</summary>
    private static bool OnAnotherThread(Func<bool> take)
    {
        var hasTaken = false;
        var thread = new Thread(() => hasTaken = take());
        thread.Start();
        thread.Join();
        return hasTaken;
    }
}
