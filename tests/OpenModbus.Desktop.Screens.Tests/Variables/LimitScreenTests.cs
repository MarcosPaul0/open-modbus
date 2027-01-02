using Avalonia.Headless.XUnit;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class LimitScreenTests
{
    [AvaloniaTheory(DisplayName = "PLAN-45 PLAN-17 a text larger than the limit of the connection is refused next to its registers, and nothing is stored")]
    [InlineData("en-US", "It has 11 registers, and the limit of the connection is 10")]
    [InlineData("pt-BR", "São 11 registradores, e o limite da conexão é 10")]
    public async Task RefusesText(string language, string reason)
    {
        using var run = await OpenAsync(10, language);
        run.OpenNewVariable("Label", "0");
        run.ChooseInterpretation(language == "pt-BR" ? "Texto ASCII" : "ASCII text");
        run.Type("VariableEditRegisters", "11");

        await run.SaveVariableAsync();

        Assert.Equal(reason, run.ErrorOf("VariableEditRegisters"));
        Assert.Empty(run.Stored[0].Variables);
        run.Type("VariableEditRegisters", "10");
        await run.SaveVariableAsync();
        Assert.Single(run.Stored[0].Variables);
    }

    [AvaloniaFact(DisplayName = "PLAN-45 a type of number larger than the limit of the connection is refused next to the type, together with the other wrong fields")]
    public async Task RefusesNumber()
    {
        using var run = await OpenAsync(1);
        run.OpenNewVariable("Total", "0");
        run.ChooseInterpretation("Unsigned integer, 32 bits");
        run.Type("VariableEditScale", "0");

        await run.SaveVariableAsync();

        Assert.Equal("It has 2 registers, and the limit of the connection is 1", run.ErrorOf("VariableEditInterpretation"));
        Assert.NotNull(run.ErrorOf("VariableEditScale"));
        Assert.Empty(run.Stored[0].Variables);
        run.ChooseInterpretation("Unsigned integer, 16 bits");
        Assert.Null(run.ErrorOf("VariableEditInterpretation"));
    }

    [AvaloniaFact(DisplayName = "PLAN-46 testing a variable larger than the limit gives the same reason and sends no request")]
    public async Task RefusesTest()
    {
        using var run = await OpenAsync(1);
        run.OpenNewVariable("Total", "0");
        run.ChooseInterpretation("Unsigned integer, 32 bits");

        await run.TestVariableAsync();

        Assert.Equal("It has 2 registers, and the limit of the connection is 1", run.ErrorOf("VariableEditInterpretation"));
        Assert.Empty(run.Server.Requests);
        run.ChooseInterpretation("Unsigned integer, 16 bits");
        await run.TestVariableAsync();
        Assert.Single(run.Server.Requests);
    }

    private static async Task<ScreenRun> OpenAsync(int registers, string language = "en-US")
    {
        var run = new ScreenRun(language);
        await run.ConnectAsync(reading: ReadingOptions.Default with { Grouping = Grouping.Create(isOn: true, 50, registers, 2000).Value! });
        run.ShowVariables();
        return run;
    }
}
