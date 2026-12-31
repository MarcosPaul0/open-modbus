using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class ScaleAndFormatScreenTests
{
    private const int Portuguese = 0;

    private static readonly string[] _fields = ["VariableEditScale", "VariableEditOffset", "VariableEditUnit", "VariableEditDecimals"];

    [AvaloniaTheory(DisplayName = "VAR-30 VAR-32 VAR-34 a register with a scale, an offset, a unit and one decimal is shown with the separator of the language, whichever is typed")]
    [InlineData("en-US", "0.1", "24.0")]
    [InlineData("en-US", "0,1", "24.0")]
    [InlineData("pt-BR", "0.1", "24,0")]
    [InlineData("pt-BR", "0,1", "24,0")]
    public async Task ShowsScaledValue(string language, string scale, string expected)
    {
        using var run = await OpenAsync(language);
        run.OpenNewVariable("Temperature", "190");
        run.Type("VariableEditScale", scale);
        run.Type("VariableEditOffset", "5");
        run.Type("VariableEditUnit", "°C");
        run.Type("VariableEditDecimals", "1");
        await run.SaveVariableAsync();

        await run.UntilValueAsync("Temperature", expected);
        Assert.Equal("°C", run.TextOf("Temperature", "VariableUnit"));

        run.PickVariable("Edit", "Temperature");
        Assert.Equal([language == "pt-BR" ? "0,1" : "0.1", "5", "°C", "1"], _fields.Select(field => run.Find<TextBox>(field).Text));
        run.Click("CancelVariable");
        Assert.False(run.IsAsking);
    }

    [AvaloniaFact(DisplayName = "VAR-30 only a number offers scale, offset, unit and decimals, which start as 1, 0 and blank")]
    public async Task OffersFieldsToNumbers()
    {
        using var run = await OpenAsync();
        run.Pick("NewVariable");
        Assert.Equal(["1", "0", "", ""], _fields.Select(field => run.Find<TextBox>(field).Text));

        foreach (var other in new[] { "ASCII text", "Single bit" })
        {
            run.ChooseInterpretation(other);
            Assert.All(_fields, field => Assert.False(run.IsShown(field)));
        }

        run.ChooseInterpretation("Floating point, 64 bits");
        Assert.All(_fields, field => Assert.True(run.IsShown(field)));
        run.Choose("VariableEditArea", 0);
        Assert.All(_fields, field => Assert.False(run.IsShown(field)));
    }

    [AvaloniaTheory(DisplayName = "VAR-36 a wrong scale, offset, unit or number of decimals shows the reason next to it, and nothing is stored or sent")]
    [InlineData("VariableEditScale", "0", "From -1,000,000,000 to 1,000,000,000, with up to 10 decimals, and not 0")]
    [InlineData("VariableEditScale", "", "From -1,000,000,000 to 1,000,000,000, with up to 10 decimals, and not 0")]
    [InlineData("VariableEditOffset", "1000000001", "From -1,000,000,000 to 1,000,000,000, with up to 10 decimals")]
    [InlineData("VariableEditDecimals", "11", "From 0 to 10")]
    [InlineData("VariableEditDecimals", "x", "From 0 to 10")]
    [InlineData("VariableEditUnit", "123456789012345678901", "Up to 20 characters")]
    public async Task RefusesField(string field, string typed, string reason)
    {
        using var run = await OpenAsync();
        run.OpenNewVariable("Level", "7");
        run.Type(field, typed);

        await run.SaveVariableAsync();

        Assert.True(run.IsEditingVariable);
        Assert.Equal(reason, run.ErrorOf(field));
        Assert.All(_fields.Where(other => other != field), other => Assert.Null(run.ErrorOf(other)));
        Assert.Empty(Assert.Single(run.Stored).Variables);
        Assert.Empty(run.Server.Requests);
    }

    [AvaloniaTheory(DisplayName = "VAR-16 a typed scale, offset, unit or number of decimals asks before it is lost")]
    [InlineData("VariableEditScale")]
    [InlineData("VariableEditOffset")]
    [InlineData("VariableEditUnit")]
    [InlineData("VariableEditDecimals")]
    public async Task AsksAboutChange(string field)
    {
        using var run = await OpenAsync();
        run.Pick("NewVariable");
        run.Type(field, "3");

        run.Click("CancelVariable");

        Assert.True(run.IsAsking);
    }

    [AvaloniaFact(DisplayName = "VAR-08 the variables and their modal are in the chosen language, and the values follow it")]
    public async Task Translates()
    {
        using var run = await OpenAsync();
        run.OpenNewVariable("Pressure", "300");
        run.ChooseInterpretation("Floating point, 32 bits");
        await run.SaveVariableAsync();
        await run.UntilValueAsync("Pressure", "123.456");
        var english = TextsNow(run);
        await run.LeaveAsync();
        run.OpenSettings();
        run.Choose("Language", Portuguese);
        await run.LeaveSettingsAsync();

        await run.ConnectStoredAsync();
        await run.UntilValueAsync("Pressure", "123,456");

        // The names that the user gave, the ones of the protocol, and the time of today are the same in both languages.
        string[] same = ["Boiler", run.TextsOf("Server")[0]!, "Pressure", "300", "float32 · ABCD", "Holding registers (FC03)", run.TextOf("Pressure", "VariableTime")!];
        Assert.Equal(same.Order(), english.Intersect(TextsNow(run)).Order());
        run.PickVariable("Edit", "Pressure");
        var modal = run.TextsIn("VariableModal");
        Assert.All(["Editar variável", "Nome", "Descrição (opcional)", "Interpretação", "Ponto flutuante, 32 bits", "Ordem dos bytes e das palavras", "Escala", "Casas decimais (opcional)", "Observar esta variável", "Salvar"], text => Assert.Contains(text, modal));
    }

    private static HashSet<string> TextsNow(ScreenRun run)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return [.. run.Window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && !string.IsNullOrEmpty(text.Text)).Select(text => text.Text!)];
    }

    private static async Task<ScreenRun> OpenAsync(string language = "en-US")
    {
        var run = new ScreenRun(language);
        ProcessValues.Serve(run.Server);
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        return run;
    }
}
