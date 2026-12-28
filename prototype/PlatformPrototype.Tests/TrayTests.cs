using Avalonia.Controls;
using static OpenModbus.PlatformPrototype.Tests.PrototypeRun;

namespace OpenModbus.PlatformPrototype.Tests;

public sealed class TrayTests(PrototypeRun run)
{
    private MainWindow Window => run.Window;

    [Fact(DisplayName = "PLAT-04 an available tray shows one icon with Open, Send notification and Exit")]
    public async Task IconAndMenu()
    {
        Assert.True(await On(() => run.App.TrayIcon.IsVisible));
        Assert.Same(run.App.TrayIcon, Assert.Single(await On(() => TrayIcon.GetIcons(run.App)!)));
        Assert.Equal(["Open", "Send notification", "Exit"], await On(() => run.App.TrayIcon.Menu!.Items.Cast<NativeMenuItem>().Select(i => i.Header!).ToArray()));
    }

    [Fact(DisplayName = "PLAT-04 the icon is not offered while no tray is available")]
    public async Task IconFollowsTray()
    {
        await run.Tray.DisappearAsync();
        await Until(run.App.TrayIcon, () => !run.App.TrayIcon.IsVisible);

        await run.Tray.AppearAsync();
        await Until(run.App.TrayIcon, () => run.App.TrayIcon.IsVisible);
    }

    [Fact(DisplayName = "PLAT-05 the window follows the tray as it disappears and appears")]
    public async Task StatusFollowsTray()
    {
        Assert.Equal("Tray: available", await On(() => Window.TrayStatus.Text));

        await run.Tray.DisappearAsync();
        await Until(Window.TrayStatus, () => Window.TrayStatus.Text == "Tray: unavailable");

        await run.Tray.AppearAsync();
        await Until(Window.TrayStatus, () => Window.TrayStatus.Text == "Tray: available");
    }

    [Fact(DisplayName = "PLAT-05 a tray service with nothing to draw the icons counts as unavailable")]
    public async Task HostMatters()
    {
        run.Tray.SetHost(false);
        await Until(Window.TrayStatus, () => Window.TrayStatus.Text == "Tray: unavailable");

        run.Tray.SetHost(true);
        await Until(Window.TrayStatus, () => Window.TrayStatus.Text == "Tray: available");
    }

    [Fact(DisplayName = "PLAT-02 PLAT-06 PLAT-07 closing hides the window, the tray still sends, and Open brings the window back")]
    public async Task HideSendAndReopen()
    {
        await Close();
        Assert.False(await On(() => Window.IsVisible));

        await Choose("Send notification");
        Assert.Equal(("High pressure", "Pressure = 8.5 bar at 14:32:10"), await run.NextNotification());
        Assert.False(await On(() => Window.IsVisible));

        await Choose("Open");
        Assert.True(await On(() => Window.IsVisible));
        Assert.Equal(WindowState.Normal, await On(() => Window.WindowState));
    }

    [Fact(DisplayName = "PLAT-07 Open restores a minimized window")]
    public async Task OpenRestoresMinimized()
    {
        await On(() => { Window.WindowState = WindowState.Minimized; return Task.CompletedTask; });

        await Choose("Open");

        Assert.Equal(WindowState.Normal, await On(() => Window.WindowState));
    }

    [Fact(DisplayName = "PLAT-09 closing without a tray minimizes the window instead of hiding it")]
    public async Task MinimizeWithoutTray()
    {
        await run.Tray.DisappearAsync();
        await Until(Window.TrayStatus, () => Window.TrayStatus.Text == "Tray: unavailable");

        await Close();
        Assert.True(await On(() => Window.IsVisible));
        Assert.Equal(WindowState.Minimized, await On(() => Window.WindowState));

        await run.Tray.AppearAsync();
        await Restore();
    }

    [Theory(DisplayName = "PLAT-10 a hidden window comes back minimized when the tray disappears")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ComesBackWhenTrayIsLost(bool wholeServiceIsLost)
    {
        await Close();
        Assert.False(await On(() => Window.IsVisible));

        if (wholeServiceIsLost)
        {
            await run.Tray.DisappearAsync();
        }
        else
        {
            run.Tray.SetHost(false);
        }

        await Until(Window, () => Window.IsVisible);
        Assert.Equal(WindowState.Minimized, await On(() => Window.WindowState));

        if (wholeServiceIsLost)
        {
            await run.Tray.AppearAsync();
        }
        else
        {
            run.Tray.SetHost(true);
        }

        await Restore();
    }

    [Fact(DisplayName = "PLAT-11 on Windows the tray counts as available")]
    public async Task Windows()
    {
        var tray = TrayDetector.For(PlatformID.Win32NT);
        await tray.StartAsync();
        Assert.True(tray.IsAvailable);
    }

    private Task Close() => On(() => { Window.Close(); return Task.CompletedTask; });

    private Task Choose(string item) =>
        On(() =>
        {
            run.App.TrayIcon.Menu!.Items.Cast<NativeMenuItem>().Single(i => i.Header == item).Command!.Execute(null);
            return Task.CompletedTask;
        });

    private async Task Restore()
    {
        await Until(Window.TrayStatus, () => Window.TrayStatus.Text == "Tray: available");
        await Choose("Open");
    }
}
