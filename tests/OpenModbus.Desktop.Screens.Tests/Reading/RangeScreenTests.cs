using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Tests.Reading;

public sealed class RangeScreenTests
{
    [AvaloniaFact(DisplayName = "TCP-17 the screen opens with holding registers, base 0, address 0, quantity 10 and says that nothing was read yet")]
    public async Task OpensWithReadDefaults()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();

        Assert.Equal((int)ModbusArea.HoldingRegisters, run.Find<ComboBox>("Area").SelectedIndex);
        Assert.Equal((int)AddressBase.Zero, run.Find<ComboBox>("Base").SelectedIndex);
        Assert.Equal(["0", "10"], new[] { "Address", "Quantity" }.Select(field => run.Find<TextBox>(field).Text));
        Assert.Equal(["Nothing was read yet"], run.TextsOf("NothingRead"));

        await run.ReadAsync();
        Assert.Empty(run.TextsOf("NothingRead"));
        Assert.Equal(10, run.Rows.Count);
    }

    [AvaloniaTheory(DisplayName = "TCP-15 reading with a wrong address or quantity shows the accepted values next to it and sends no request")]
    [InlineData("Address", "65536", "From 0 to 65535")]
    [InlineData("Address", "x", "From 0 to 65535")]
    [InlineData("Quantity", "0", "From 1 to 125")]
    [InlineData("Quantity", "126", "From 1 to 125")]
    public async Task RefusesRangeField(string field, string entered, string error)
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Type(field, entered);

        await run.ReadAsync();

        Assert.Equal(error, run.ErrorOf(field));
        Assert.Empty(run.Server.Requests);
    }

    [AvaloniaFact(DisplayName = "TCP-15 the accepted quantity follows the data type and the end of the address space")]
    public async Task QuantityFollowsRange()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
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
}
