using static OpenModbus.PlatformPrototype.Tests.PrototypeRun;

namespace OpenModbus.PlatformPrototype.Tests;

public sealed class NotificationTests(PrototypeRun run)
{
    [Fact(DisplayName = "PLAT-01 the button sends one native notification with alert, variable, value and local time")]
    public async Task ButtonSends()
    {
        await Click(run.Window.SendButton);

        Assert.Equal(("High pressure", "Pressure = 8.5 bar at 14:32:10"), await run.NextNotification());
        Assert.False(run.Portal.Received.Reader.TryRead(out _));
    }

    [Fact(DisplayName = "PLAT-03 a missing notification service is shown in the window and the program keeps running")]
    public async Task ServiceMissing()
    {
        await run.Portal.DisappearAsync();
        await Click(run.Window.SendButton);
        await Until(run.Window.NotificationStatus, () => run.Window.NotificationStatus.IsVisible);
        Assert.Equal("Notifications: unavailable", await On(() => run.Window.NotificationStatus.Text));

        await run.Portal.AppearAsync();
        await AssertStillSends();
    }

    [Fact(DisplayName = "PLAT-03 a refused notification is shown in the window and does not end the program")]
    public async Task ServiceRefuses()
    {
        run.Portal.RefusesNotifications = true;
        await Click(run.Window.SendButton);
        await Until(run.Window.NotificationStatus, () => run.Window.NotificationStatus.IsVisible);
        Assert.Equal("Notifications: unavailable", await On(() => run.Window.NotificationStatus.Text));

        run.Portal.RefusesNotifications = false;
        await AssertStillSends();
    }

    private async Task AssertStillSends()
    {
        await Click(run.Window.SendButton);
        await run.NextNotification();
        await Until(run.Window.NotificationStatus, () => !run.Window.NotificationStatus.IsVisible);
    }
}
