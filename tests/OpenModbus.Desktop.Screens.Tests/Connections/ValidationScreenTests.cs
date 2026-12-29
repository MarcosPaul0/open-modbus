using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Domain.Variables;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ValidationScreenTests
{
    [AvaloniaFact(DisplayName = "TCP-01 the application opens with an empty host, port 502, Unit ID 1, timeout 1000 ms and Disconnected")]
    public void OpensWithConnectionDefaults()
    {
        using var run = new ScreenRun();

        Assert.Equal(["", "502", "1", "1000"], new[] { "Host", "Port", "Unit", "Timeout" }.Select(field => run.Find<TextBox>(field).Text));
        Assert.Equal("Disconnected", run.Find<Badge>("ConnectionState").Text);
    }

    [AvaloniaFact(DisplayName = "TCP-17 the application opens with holding registers, base 0, address 0, quantity 10 and says that nothing was read yet")]
    public async Task OpensWithReadDefaults()
    {
        using var run = new ScreenRun();

        Assert.Equal((int)ModbusArea.HoldingRegisters, run.Find<ComboBox>("Area").SelectedIndex);
        Assert.Equal((int)AddressBase.Zero, run.Find<ComboBox>("Base").SelectedIndex);
        Assert.Equal(["0", "10"], new[] { "Address", "Quantity" }.Select(field => run.Find<TextBox>(field).Text));
        Assert.Equal(["Nothing was read yet"], run.TextsOf("NothingRead"));

        run.PointToServer();
        await run.ReadAsync();
        Assert.Empty(run.TextsOf("NothingRead"));
        Assert.Equal(10, run.Rows.Count);
    }

    [AvaloniaTheory(DisplayName = "TCP-02 reading with a wrong connection field shows the accepted values next to it and contacts no server")]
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

    [AvaloniaTheory(DisplayName = "TCP-15 reading with a wrong address or quantity shows the accepted values next to it and sends no request")]
    [InlineData("Address", "65536", "From 0 to 65535")]
    [InlineData("Address", "x", "From 0 to 65535")]
    [InlineData("Quantity", "0", "From 1 to 125")]
    [InlineData("Quantity", "126", "From 1 to 125")]
    public async Task RefusesRangeField(string field, string entered, string error) => await AssertRefusedAsync(field, entered, error);

    [AvaloniaFact(DisplayName = "TCP-15 the accepted quantity follows the data type and the end of the address space")]
    public async Task QuantityFollowsRange()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Choose(ModbusArea.Coils);
        run.Type("Quantity", "2001");
        await run.ReadAsync();
        Assert.Equal("From 1 to 2000", run.ErrorOf("Quantity"));

        run.Choose("Base", 1);
        run.Type("Address", "65535");
        run.Type("Quantity", "3");
        await run.ReadAsync();
        Assert.Equal("From 1 to 2", run.ErrorOf("Quantity"));

        run.Type("Address", "0");
        await run.ReadAsync();
        Assert.Equal("From 1 to 65536", run.ErrorOf("Address"));
        Assert.Empty(run.Server.Requests);
    }

    [AvaloniaFact(DisplayName = "TCP-02 every wrong field is marked at once, and correcting them lets the read happen")]
    public async Task MarksEveryField()
    {
        using var run = new ScreenRun();
        run.Type("Port", "0");
        run.Type("Quantity", "0");
        await run.ReadAsync();
        Assert.NotNull(run.ErrorOf("Host"));
        Assert.NotNull(run.ErrorOf("Port"));
        Assert.NotNull(run.ErrorOf("Quantity"));

        run.PointToServer();
        run.Type("Quantity", "1");
        Assert.All(["Host", "Port", "Quantity"], field => Assert.Null(run.ErrorOf(field)));
        await run.ReadAsync();
        Assert.Single(run.Server.Requests);
    }

    [AvaloniaFact(DisplayName = "TCP-03 spaces around the host are ignored")]
    public async Task IgnoresSpaces()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Host", $"  {SimulatedServer.Host} ");

        await run.ReadAsync();

        Assert.Single(run.Server.Requests);
    }

    private static async Task AssertRefusedAsync(string field, string entered, string error)
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type(field, entered);

        await run.ReadAsync();

        Assert.Equal(error, run.ErrorOf(field));
        Assert.Equal(0, run.Server.AcceptedConnections);
    }
}
