using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ValidationScreenTests
{
    [AvaloniaFact(DisplayName = "TCP-01 a new connection starts with an empty host, port 502, Unit ID 1, and timeout 1000 ms")]
    public void OpensWithConnectionDefaults()
    {
        using var run = new ScreenRun();
        run.Click("NewConnection");

        Assert.Equal(["", "502", "1", "1000"], new[] { "Host", "Port", "Unit", "Timeout" }.Select(field => run.Find<TextBox>(field).Text));
    }

    [AvaloniaTheory(DisplayName = "TCP-02 testing with a wrong connection field shows the accepted values next to it and contacts no server")]
    [InlineData("Host", " ", "Enter a name or an IP address")]
    [InlineData("Port", "0", "From 1 to 65535")]
    [InlineData("Port", "65536", "From 1 to 65535")]
    [InlineData("Port", "5a", "From 1 to 65535")]
    [InlineData("Port", "99999999999", "From 1 to 65535")]
    [InlineData("Unit", "256", "From 0 to 255")]
    [InlineData("Unit", "-1", "From 0 to 255")]
    [InlineData("Unit", "", "From 0 to 255")]
    [InlineData("Timeout", "99", "From 100 to 60000")]
    [InlineData("Timeout", "60001", "From 100 to 60000")]
    [InlineData("Timeout", "1.5", "From 100 to 60000")]
    public async Task RefusesConnectionField(string field, string entered, string error) => await AssertRefusedAsync(field, entered, error);

    [AvaloniaFact(DisplayName = "TCP-02 every wrong field is marked at once, and correcting them lets the test happen")]
    public async Task MarksEveryField()
    {
        using var run = new ScreenRun();
        run.Click("NewConnection");
        run.Type("Port", "0");
        await run.TestAsync();
        Assert.NotNull(run.ErrorOf("Host"));
        Assert.NotNull(run.ErrorOf("Port"));

        run.PointToServer();
        Assert.All(["Host", "Port"], field => Assert.Null(run.ErrorOf(field)));
        await run.TestAsync();
        Assert.Single(run.Server.Requests);
    }

    [AvaloniaFact(DisplayName = "TCP-03 spaces around the host are ignored")]
    public async Task IgnoresSpaces()
    {
        using var run = new ScreenRun();
        run.OpenNew();
        run.Type("Host", $"  {SimulatedServer.Host} ");

        await run.TestAsync();

        Assert.Single(run.Server.Requests);
    }

    private static async Task AssertRefusedAsync(string field, string entered, string error)
    {
        using var run = new ScreenRun();
        run.OpenNew();
        run.Type(field, entered);

        await run.TestAsync();

        Assert.Equal(error, run.ErrorOf(field));
        Assert.Equal(0, run.Server.AcceptedConnections);
    }
}
