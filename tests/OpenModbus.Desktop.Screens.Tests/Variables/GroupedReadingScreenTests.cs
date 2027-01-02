using Avalonia.Headless.XUnit;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class GroupedReadingScreenTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [AvaloniaTheory(DisplayName = "PLAN-16 the screen says how many requests read the variables, and follows a change")]
    [InlineData("en-US", "1 variable in 1 request", "2 variables in 1 request", "3 variables in 2 requests")]
    [InlineData("pt-BR", "1 variável em 1 requisição", "2 variáveis em 1 requisição", "3 variáveis em 2 requisições")]
    public async Task ShowsSummary(string language, string one, string two, string three)
    {
        using var run = new ScreenRun(language);
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        Assert.Empty(run.TextsOf("VariablesSummary"));

        await run.CreateVariableAsync("Level", "7");
        await run.UntilAsync(() => run.TextsOf("VariablesSummary") is [{ } text] && text.Split(" · ")[0] == one);
        await run.CreateVariableAsync("Pump", "9");
        await run.UntilAsync(() => run.TextsOf("VariablesSummary") is [{ } text] && text.Split(" · ")[0] == two);
        await run.CreateVariableAsync("Far", "150");
        await run.UntilAsync(() => run.TextsOf("VariablesSummary") is [{ } text] && text.Split(" · ")[0] == three);
        Assert.Single(run.TextsOf("VariablesMessage"));
    }

    [AvaloniaTheory(DisplayName = "PLAN-35 a drop during a request of several variables tells the addresses sent")]
    [InlineData("en-US", "The connection dropped while holding registers 7 to 9 were being read. The device did not answer within 60000 ms.")]
    [InlineData("pt-BR", "A conexão caiu ao ler holding registers 7 a 9. O dispositivo não respondeu em 60000 ms.")]
    public Task TellsAddresses(string language, string reason) => DropAsync(language, reason, "Level", "Pump");

    [AvaloniaFact(DisplayName = "PLAN-36 a drop during the request of a single variable tells its name")]
    public Task TellsName() => DropAsync("en-US", "The connection dropped while \"Level\" was being read. The device did not answer within 60000 ms.", "Level");

    [AvaloniaFact(DisplayName = "PLAN-30 an invalid address between two valid ones shows the error on its own variable and the values of the others")]
    public async Task ShowsOneError()
    {
        using var run = new ScreenRun();
        ProcessValues.Serve(run.Server);
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        foreach (var (name, address) in new[] { ("Left", "307"), ("Bad", "308"), ("Right", "310") })
        {
            await run.CreateVariableAsync(name, address);
        }

        await run.Time.NextCycleAsync(Token);

        await run.UntilAsync(() => run.TextsOf("VariablesSummary") is [{ } text] && text.StartsWith("3 variables in 3 requests", StringComparison.Ordinal));
        Assert.Contains(run.Server.Requests, request => (request.Address, request.Quantity) == (307, 4));
        await run.UntilAsync(() => run.StateOf("Bad") == "Exception 02: Illegal data address");
        await run.UntilAsync(() => run.ValueOf("Left") is not null && run.ValueOf("Right") is not null);
        Assert.Equal((null, null, null), (run.StateOf("Left"), run.StateOf("Right"), run.ValueOf("Bad")));
    }

    private static async Task DropAsync(string language, string reason, params string[] variables)
    {
        using var run = new ScreenRun(language);
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        foreach (var (index, name) in variables.Index())
        {
            await run.CreateVariableAsync(name, $"{7 + (2 * index)}");
            await run.UntilValueAsync(name, $"{7 + (2 * index)}");
        }

        run.Server.StaySilent();
        var before = run.Server.Requests.Count;
        await run.Time.NextCycleAsync(Token);
        await run.Server.WaitForRequestsAsync(before + 1, Token);
        run.Time.Advance(TimeSpan.FromSeconds(60));

        await run.UntilAsync(() => run.TextsOf("DropReason") is [not null]);
        Assert.Equal([reason], run.TextsOf("DropReason"));
    }
}
