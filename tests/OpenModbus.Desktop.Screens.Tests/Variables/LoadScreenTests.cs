using Avalonia.Headless.XUnit;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class LoadScreenTests
{
    [AvaloniaTheory(DisplayName = "LIVE-50 LIVE-53 LIVE-54 LIVE-69 the summary tells the load, and a warning says what a high one means")]
    [InlineData("en-US", 9, "1 variable in 1 request · load below 1%", null)]
    [InlineData("en-US", 120, "1 variable in 1 request · load 12%", null)]
    [InlineData("en-US", 850, "1 variable in 1 request · load 85%", "Readings may be late: the device is busy almost all the time.")]
    [InlineData("en-US", 1300, "1 variable in 1 request · load 130%", "The device cannot meet the intervals. Make them longer or pause variables.")]
    [InlineData("pt-BR", 9, "1 variável em 1 requisição · carga abaixo de 1%", null)]
    [InlineData("pt-BR", 850, "1 variável em 1 requisição · carga 85%", "As leituras podem atrasar: o dispositivo fica ocupado quase o tempo todo.")]
    [InlineData("pt-BR", 1300, "1 variável em 1 requisição · carga 130%", "O dispositivo não consegue cumprir os intervalos. Aumente-os ou pause variáveis.")]
    public async Task ShowsLoad(string language, int milliseconds, string summary, string? warning)
    {
        using var run = await OpenAsync(language, milliseconds);

        await run.UntilAsync(() => run.TextsOf("VariablesSummary") is [var text] && text == summary);

        Assert.Equal(warning is null ? [] : [warning], run.TextsOf("LoadWarning"));
    }

    [AvaloniaFact(DisplayName = "LIVE-54 LIVE-55 a longer interval is accepted under a high load and ends the warning")]
    public async Task EndsWarning()
    {
        using var run = await OpenAsync("en-US", 1300);
        await run.UntilAsync(() => run.IsShown("LoadWarning"));

        run.PickVariable("Edit", "Level");
        run.Type("VariableEditInterval", "10000");
        await run.SaveVariableAsync();

        await run.UntilAsync(() => run.TextsOf("VariablesSummary") is ["1 variable in 1 request · load 13%"]);
        Assert.False(run.IsShown("LoadWarning"));
    }

    /// <summary>Opens a connection with one variable, whose first answer takes that long.</summary>
    private static async Task<ScreenRun> OpenAsync(string language, int milliseconds)
    {
        var run = new ScreenRun(language);
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        var isFirst = true;
        run.Server.Behavior = _ =>
        {
            if (isFirst)
            {
                isFirst = false;
                run.Time.Advance(TimeSpan.FromMilliseconds(milliseconds));
            }

            return Task.FromResult<SimulatedReply>(new SimulatedReply.Normal());
        };
        await run.CreateVariableAsync("Level", "7");
        return run;
    }
}
