using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Tests.Variables;

public sealed class IntervalScreenTests
{
    [AvaloniaFact(DisplayName = "PLAN-10 a new connection has an interval of 1000 ms, and the one that is saved is there when the form opens again")]
    public async Task EditsIntervalOfConnection()
    {
        using var run = new ScreenRun();
        run.OpenNew("Boiler");
        Assert.Equal("1000", run.Find<TextBox>("Interval").Text);
        run.Type("Interval", "2500");
        await run.SaveAsync();

        run.OpenEdit("Boiler");

        Assert.Equal("2500", run.Find<TextBox>("Interval").Text);
        Assert.Equal(2500, run.Stored[0].Reading.Interval.Value);
    }

    [AvaloniaTheory(DisplayName = "PLAN-13 a wrong interval of a connection shows the accepted values next to it and stores nothing")]
    [InlineData("99")]
    [InlineData("3600001")]
    [InlineData("1.5")]
    [InlineData("")]
    public async Task RefusesIntervalOfConnection(string entered)
    {
        using var run = new ScreenRun();
        run.OpenNew("Boiler");
        run.Type("Interval", entered);

        await run.SaveAsync();

        Assert.True(run.IsEditing);
        Assert.Equal("From 100 to 3600000", run.ErrorOf("Interval"));
        Assert.Empty(run.Stored);
    }

    [AvaloniaTheory(DisplayName = "PLAN-11 PLAN-15 PLAN-17 the interval of a variable starts blank and tells which one applies, and the table shows it")]
    [InlineData("en-US", "Blank uses the one of the connection: 1000 ms", "Every 1000 ms (connection)", "Every 5000 ms")]
    [InlineData("pt-BR", "Vazio usa o da conexão: 1000 ms", "A cada 1000 ms (conexão)", "A cada 5000 ms")]
    public async Task EditsIntervalOfVariable(string language, string hint, string inherited, string own)
    {
        using var run = await OpenAsync(language);
        run.OpenNewVariable("Level", "7");
        Assert.True(string.IsNullOrEmpty(run.Find<TextBox>("VariableEditInterval").Text));
        Assert.Equal(hint, run.Find<Control>("VariableEditInterval").FindAncestorOfType<Field>()!.Hint);
        await run.SaveVariableAsync();
        Assert.Equal(inherited, run.TextOf("Level", "VariableInterval"));

        run.PickVariable("Edit", "Level");
        run.Type("VariableEditInterval", "5000");
        await run.SaveVariableAsync();

        Assert.Equal(own, run.TextOf("Level", "VariableInterval"));
        run.PickVariable("Edit", "Level");
        Assert.Equal("5000", run.Find<TextBox>("VariableEditInterval").Text);
    }

    [AvaloniaTheory(DisplayName = "PLAN-14 a wrong interval of a variable shows the accepted values next to it and stores nothing")]
    [InlineData("99")]
    [InlineData("3600001")]
    [InlineData("1s")]
    public async Task RefusesIntervalOfVariable(string entered)
    {
        using var run = await OpenAsync("en-US");
        run.OpenNewVariable("Level", "7");
        run.Type("VariableEditInterval", entered);

        await run.SaveVariableAsync();

        Assert.True(run.IsEditingVariable);
        Assert.Equal("Blank, or from 100 to 3600000", run.ErrorOf("VariableEditInterval"));
        Assert.Empty(run.Stored[0].Variables);
    }

    [AvaloniaFact(DisplayName = "PLAN-23 another interval is saved over the same connection, and the value stays on screen")]
    public async Task KeepsValue()
    {
        using var run = await OpenAsync("en-US");
        await run.CreateVariableAsync("Level", "7");
        await run.UntilValueAsync("Level", "7");
        run.Server.StaySilent();

        run.PickVariable("Edit", "Level");
        run.Type("VariableEditInterval", "5000");
        await run.SaveVariableAsync();

        Assert.Equal(("7", null), (run.ValueOf("Level"), run.StateOf("Level")));
        Assert.Equal(1, run.Server.AcceptedConnections);
    }

    private static async Task<ScreenRun> OpenAsync(string language)
    {
        var run = new ScreenRun(language);
        await run.ConnectAsync(timeout: "60000");
        run.ShowVariables();
        return run;
    }
}
