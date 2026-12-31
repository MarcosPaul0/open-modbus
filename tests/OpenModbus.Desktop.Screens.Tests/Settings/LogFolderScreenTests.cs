using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Shell;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Settings;

public sealed class LogFolderScreenTests
{
    [AvaloniaFact(DisplayName = "LIVE-68 Open log folder creates the folder logs of the configuration and opens it")]
    public async Task OpensFolder()
    {
        using var run = new ScreenRun();
        run.OpenSettings();

        await OpenAsync(run);

        Assert.Equal((Path.Combine(run.Folder.Path, "logs"), true), (run.Folders.Opened, run.Folders.Existed));
        Assert.Empty(run.TextsOf("Message"));
    }

    [AvaloniaTheory(DisplayName = "LIVE-68 LIVE-69 a folder that does not open is told by its path, in the language in use")]
    [InlineData("en-US", "Open log folder", "The folder could not be opened. It is at ")]
    [InlineData("pt-BR", "Abrir pasta do log", "Não foi possível abrir a pasta. Ela fica em ")]
    public async Task TellsPath(string language, string button, string message)
    {
        using var run = new ScreenRun(language);
        run.Folders.IsUnavailable = true;
        run.OpenSettings();
        Assert.Equal(button, run.Find<Avalonia.Controls.Button>("OpenLogFolder").Content);

        await OpenAsync(run);

        Assert.Equal([message + Path.Combine(run.Folder.Path, "logs")], run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "LIVE-68 a folder that cannot be created is told by its path, and the system is not asked to open it")]
    public async Task TellsPathWhenNotCreated()
    {
        using var run = new ScreenRun();
        await File.WriteAllTextAsync(Path.Combine(run.Folder.Path, "logs"), "", TestContext.Current.CancellationToken);
        run.OpenSettings();

        await OpenAsync(run);

        Assert.Null(run.Folders.Opened);
        Assert.Single(run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "LIVE-60 LIVE-67 the application writes a drop to its log, and goes on without a message when it cannot")]
    public async Task WritesDrop()
    {
        foreach (var canWrite in new[] { true, false })
        {
            using var run = new ScreenRun();
            var log = Path.Combine(run.Folder.Path, "logs");
            if (!canWrite)
            {
                await File.WriteAllTextAsync(log, "", TestContext.Current.CancellationToken);
            }

            await run.ConnectAsync();
            await run.StoreElsewhereAsync("Level", "7");
            run.ShowVariables();
            await run.UntilValueAsync("Level", "7");
            run.Server.Behavior = _ => Task.FromResult<SimulatedReply>(new SimulatedReply.Close());
            await run.Time.NextCycleAsync(TestContext.Current.CancellationToken);
            await run.UntilAsync(() => run.StateOf("Level") == "Out of date");
            run.Click("Back");
            await (run.OpenConnection.BackCommand.ExecutionTask ?? Task.CompletedTask);

            Assert.Empty(run.TextsOf("Message"));
            if (canWrite)
            {
                var lines = await File.ReadAllLinesAsync(Path.Combine(log, "openmodbus.log"), TestContext.Current.CancellationToken);
                Assert.Contains($" ERROR connection-dropped connection=\"Boiler\" server=\"127.0.0.1:{run.Server.Port}\" reason=ClosedByServer", lines[0], StringComparison.Ordinal);
                Assert.EndsWith(" by=user", lines[^1], StringComparison.Ordinal);
            }
        }
    }

    [AvaloniaFact(DisplayName = "LIVE-60 returning to the list during a one-off read is not a drop, and writes nothing")]
    public async Task LogsNoDropWhenLeaving()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync(timeout: "60000");
        run.Server.StaySilent();
        run.Click("Read");
        await run.Server.WaitForRequestsAsync(1, TestContext.Current.CancellationToken);

        await run.LeaveAsync();

        Assert.Equal(["Boiler"], run.Connections);
        Assert.False(Directory.Exists(Path.Combine(run.Folder.Path, "logs")));
    }

    [Fact(DisplayName = "LIVE-68 on Linux a program that fails, or that does not exist, did not open the folder, and one that goes on did")]
    public async Task TellsWhetherProgramOpened()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux opens a folder through another program.");
        using var folder = new TemporaryFolder();
        var patience = TimeSpan.FromSeconds(20);

        Assert.True(await WindowFolderOpener.RunAsync("true", folder.Path, patience));
        Assert.False(await WindowFolderOpener.RunAsync("false", folder.Path, patience));
        Assert.False(await WindowFolderOpener.RunAsync("openmodbus-missing-program", folder.Path, patience));
        Assert.True(await WindowFolderOpener.RunAsync("sleep", "2", TimeSpan.FromMilliseconds(50)));
    }

    private static async Task OpenAsync(ScreenRun run)
    {
        run.Click("OpenLogFolder");
        await (run.Settings.OpenLogFolderCommand.ExecutionTask ?? throw new InvalidOperationException("The click did not open the folder."));
    }
}
