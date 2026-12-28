namespace OpenModbus.PlatformPrototype.Tests;

public sealed class ExitTests(PrototypeRun run)
{
    [Theory(DisplayName = "PLAT-08 Exit ends the process with exit code 0")]
    [InlineData("tray")]
    [InlineData("window")]
    public async Task Exits(string from) =>
        Assert.Equal(0, (await ExitScenario.RunAsync(from, run.BusAddress)).ExitCode);

    [Fact(DisplayName = "PLAT-03 PLAT-09 a desktop with neither service from the start is reported, and closing minimizes")]
    public async Task NoServices()
    {
        using var emptyBus = new IsolatedBus();

        var (exitCode, output) = await ExitScenario.RunAsync("no services", emptyBus.Address);

        Assert.Equal("Notifications: unavailable|Tray: unavailable|True|Minimized", output.Trim());
        Assert.Equal(0, exitCode);
    }

    [Fact(DisplayName = "PLAT-01 a notification service that starts after the program is used")]
    public async Task LateService()
    {
        using var emptyBus = new IsolatedBus();

        var portal = new FakePortal(emptyBus.Address);

        var (exitCode, unavailableIsShown) = await ExitScenario.RunAsync("late service", emptyBus.Address, portal.StartAsync);

        Assert.True(portal.Received.Reader.TryRead(out var notification));
        Assert.Equal("High pressure", notification.Title);
        Assert.StartsWith("Pressure = 8.5 bar at ", notification.Body);
        Assert.Equal("False", unavailableIsShown.Trim());
        Assert.Equal(0, exitCode);
    }
}
