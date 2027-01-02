using Avalonia.Headless.XUnit;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Background;

public sealed class LastConnectionScreenTests
{
    [AvaloniaFact(DisplayName = "BACK-43 BACK-47 the connection that is open when the application exits is remembered, and one that was left is not")]
    public async Task RemembersOpen()
    {
        using var folder = new TemporaryFolder();
        using var server = SimulatedServer.Start();
        using (var run = new ScreenRun(folder: folder, server: server))
        {
            await run.ConnectAsync();
            run.Exit();
            await run.UntilEndedAsync();
        }

        using (var next = new ScreenRun(folder: folder, server: server, isBySystem: true))
        {
            Assert.Equal(Assert.Single(next.Stored).Id, next.LastOpen);
            next.PickInTray(0);
            await next.UntilAsync(() => next.OpenConnection.IsConnected);
            await next.LeaveAsync();
            Assert.Null(next.LastOpen);
            next.Exit();
            await next.UntilEndedAsync();
        }

        using var last = new ScreenRun(folder: folder, server: server, isBySystem: true);
        Assert.Null(last.LastOpen);
    }
}
