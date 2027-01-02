using System.Diagnostics;
using OpenModbus.Application.Background;

namespace OpenModbus.Desktop.Tests;

public sealed class SingleInstanceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "BACK-50 BACK-51 a second start by the user ends with exit code 0, touches nothing and shows the window of the first")]
    public async Task ShowsFirst()
    {
        using var first = new ApplicationProcess("hidden window");
        await first.UntilReadyAsync(Token);
        var before = Files(first);

        using var second = new ApplicationProcess("nothing", first);

        Assert.Null(await second.ReadLineAsync(Token));
        Assert.Equal(0, await second.UntilEndedAsync(Token));
        Assert.Equal("shown", await first.ReadLineAsync(Token));
        Assert.Equal(before, Files(first));
    }

    [Fact(DisplayName = "BACK-50 BACK-51 a second start by the system ends with exit code 0 and leaves the first as it is")]
    public async Task LeavesFirst()
    {
        using var first = new ApplicationProcess("hidden window");
        await first.UntilReadyAsync(Token);

        using var second = new ApplicationProcess("nothing", first, arguments: StartArguments.BySystem);
        Assert.Null(await second.ReadLineAsync(Token));
        Assert.Equal(0, await second.UntilEndedAsync(Token));

        // Whatever the first one said before it ended would come now.
        await first.GoOnAsync();
        Assert.Null(await first.ReadLineAsync(Token));
    }

    [Fact(DisplayName = "BACK-52 after a crash or a kill the next start opens normally")]
    public async Task OpensAfterKill()
    {
        using var first = new ApplicationProcess("nothing");
        await first.UntilReadyAsync(Token);
        first.Kill();

        using var second = new ApplicationProcess("nothing", first);

        await second.UntilReadyAsync(Token);
    }

    [Fact(DisplayName = "BACK-53 when the first does not answer within 5 s the second ends, and tells why in the error output")]
    public async Task GivesUpSilentFirst()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no signal that stops a process.");
        using var first = new ApplicationProcess("nothing");
        await first.UntilReadyAsync(Token);
        using var stop = Process.Start("kill", ["-STOP", $"{first.Id}"]);
        await stop.WaitForExitAsync(Token);

        using var second = new ApplicationProcess("nothing", first);

        Assert.Null(await second.ReadLineAsync(Token));
        Assert.Equal(0, await second.UntilEndedAsync(Token));
        Assert.Contains("OpenModbus", await second.ReadErrorsAsync(Token), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "BACK-50 a start while the first is ending waits for its end and opens normally")]
    public async Task OpensAfterExit()
    {
        using var first = new ApplicationProcess("hanging device");
        await first.UntilReadyAsync(Token);
        await first.GoOnAsync();

        using var second = new ApplicationProcess("nothing", first);

        await second.UntilReadyAsync(Token);
        Assert.Equal(0, await first.UntilEndedAsync(Token));
    }

    [Fact(DisplayName = "BACK-54 the running application listens on no network port")]
    public async Task OpensNoPort()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux tells the ports of a process in its files.");
        using var application = new ApplicationProcess("nothing");
        await application.UntilReadyAsync(Token);

        var sockets = Directory.GetFiles($"/proc/{application.Id}/fd")
            .Select(file => new FileInfo(file).LinkTarget)
            .Where(target => target?.StartsWith("socket:[", StringComparison.Ordinal) == true)
            .Select(target => target![8..^1])
            .ToHashSet();
        var network = new[] { "tcp", "tcp6", "udp", "udp6", "raw", "raw6" }
            .SelectMany(kind => File.ReadLines($"/proc/{application.Id}/net/{kind}").Skip(1))
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[9]);

        // The pipe is one of them, so the list is not empty by mistake.
        Assert.NotEmpty(sockets);
        Assert.DoesNotContain(network, sockets.Contains);
    }

    private static IReadOnlyList<string> Files(ApplicationProcess application) =>
        [.. Directory.GetFiles(application.Configuration, "*", SearchOption.AllDirectories).Order().Select(file => $"{file} {File.GetLastWriteTimeUtc(file):O}")];
}
