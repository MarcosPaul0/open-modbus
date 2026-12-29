using Avalonia.Headless.XUnit;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ReadScreenTests
{
    [AvaloniaTheory(DisplayName = "TCP-08 choosing a data type and clicking Read sends one request with its function")]
    [InlineData(ModbusArea.Coils, 1)]
    [InlineData(ModbusArea.DiscreteInputs, 2)]
    [InlineData(ModbusArea.HoldingRegisters, 3)]
    [InlineData(ModbusArea.InputRegisters, 4)]
    public async Task ReadsChosenArea(ModbusArea area, byte function)
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Type("Unit", "7");
        run.Choose(area);
        run.Type("Address", "30");
        run.Type("Quantity", "3");

        await run.ReadAsync();

        var request = Assert.Single(run.Server.Requests);
        Assert.Equal((7, function, 30, 3), (request.Unit, request.Function, request.Address, request.Quantity));
    }

    [AvaloniaFact(DisplayName = "TCP-10 a read of coils shows one row per bit with its address and 0 or 1")]
    public async Task ShowsBits()
    {
        using var run = new ScreenRun();
        run.PointToServer();
        run.Choose(ModbusArea.Coils);
        run.Type("Address", "5");
        run.Type("Quantity", "3");

        await run.ReadAsync();

        Assert.Equal(["5", "6", "7"], run.TextsOf("RowAddress"));
        Assert.Equal(["5", "6", "7"], run.TextsOf("RowSentAddress"));
        Assert.Equal(["0", "1", "0"], run.TextsOf("RowValue"));
    }
}
