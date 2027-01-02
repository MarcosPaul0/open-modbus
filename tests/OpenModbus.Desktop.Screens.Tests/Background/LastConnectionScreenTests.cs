using Avalonia.Headless.XUnit;

namespace OpenModbus.Desktop.Screens.Tests.Background;

public sealed class LastConnectionScreenTests
{
    [AvaloniaFact(DisplayName = "BACK-43 BACK-47 the connection that is open when the application exits is remembered, and one that was left is not")]
    public async Task RemembersOpen()
    {
        using var folder = new TemporaryFolder();
        using (var run = new ScreenRun(folder: folder))
        {
            await run.ConnectAsync();
            run.Exit();
            await run.UntilEndedAsync();
        }

        using (var next = new ScreenRun(folder: folder))
        {
            Assert.Equal(Assert.Single(next.Stored).Id, next.LastOpen);
            await next.ConnectAsync(name: "Pump");
            Assert.Equal(next.Stored.Single(profile => profile.Name.Value == "Pump").Id, next.LastOpen);
            await next.LeaveAsync();
            Assert.Null(next.LastOpen);
            next.Exit();
            await next.UntilEndedAsync();
        }

        using var last = new ScreenRun(folder: folder);
        Assert.Null(last.LastOpen);
    }
}
