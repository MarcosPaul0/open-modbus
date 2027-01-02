using System.Diagnostics;

namespace OpenModbus.Desktop.Tests;

public sealed class ExitTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "BACK-32 Exit ends the process with exit code 0 within 5 s, also while the device never answers")]
    [InlineData("nothing")]
    [InlineData("hanging device")]
    public async Task EndsProcess(string scenario)
    {
        using var application = new ApplicationProcess(scenario);
        await application.UntilReadyAsync(Token);

        var started = Stopwatch.GetTimestamp();
        await application.GoOnAsync();

        Assert.Equal(0, await application.UntilEndedAsync(Token));
        Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(5));
    }

    [Theory(DisplayName = "BACK-32 Exit ends the process with exit code 0 within 5 s while the test of a form never returns, after Discard if something was typed")]
    [InlineData("hanging test")]
    [InlineData("hanging variable test")]
    public async Task EndsDuringTest(string scenario)
    {
        using var application = new ApplicationProcess(scenario);
        await application.UntilReadyAsync(Token);

        var started = Stopwatch.GetTimestamp();
        await application.GoOnAsync();

        Assert.Null(await application.ReadLineAsync(Token));
        Assert.Equal(0, await application.UntilEndedAsync(Token));
        Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(5));
    }

    [Fact(DisplayName = "BACK-34 the end of the session ends the application without a question, also with typed changes")]
    public async Task EndsWithSession()
    {
        using var application = new ApplicationProcess("typed changes");
        await application.UntilReadyAsync(Token);

        await application.GoOnAsync();

        Assert.Equal(0, await application.UntilEndedAsync(Token));
    }

    [Theory(DisplayName = "BACK-34 the signal that ends a process on Linux and macOS ends the application with exit code 0, also with typed changes or a device that never answers")]
    [InlineData("typed changes")]
    [InlineData("hanging device")]
    public async Task EndsWithSignal(string scenario)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no such signal.");
        using var application = new ApplicationProcess(scenario);
        await application.UntilReadyAsync(Token);

        using var kill = Process.Start("kill", ["-TERM", $"{application.Id}"]);
        await kill.WaitForExitAsync(Token);

        Assert.Equal(0, await application.UntilEndedAsync(Token));
    }
}
