using Avalonia.Headless.XUnit;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class DuplicateAndRemoveScreenTests
{
    [AvaloniaTheory(DisplayName = "PROF-15 Duplicate stores and lists a copy named in the language in use, with the same settings")]
    [InlineData("en-US", "Boiler (copy)", "Boiler (copy) (2)")]
    [InlineData("pt-BR", "Boiler (cópia)", "Boiler (cópia) (2)")]
    public async Task Duplicates(string language, string first, string second)
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(language, folder);
        await run.CreateAsync("Pump", "Boiler");
        var settings = run.FormOf("Boiler").Skip(1).ToList();
        Assert.Equal("2", settings[2]);

        run.Pick("Duplicate", "Boiler");
        await run.SettleAsync();
        Assert.Equal(["Boiler", first, "Pump"], run.Connections);
        run.Pick("Duplicate", "Boiler");
        await run.SettleAsync();

        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Boiler", first, second, "Pump"], again.Connections);
        Assert.Equal([first, .. settings], again.FormOf(first));
        Assert.Equal([second, .. settings], again.FormOf(second));
    }

    [AvaloniaFact(DisplayName = "VAR-69 a copy has equal variables, and a change to one connection does not change the other")]
    public async Task DuplicatesVariables()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.ConnectAsync();
        await run.StoreVariablesAsync(["Level", "Pressure"]);
        await run.LeaveAsync();
        var original = run.Stored.Single();

        run.Pick("Duplicate", "Boiler");
        await run.SettleAsync();

        Assert.Equal(["Level", "Pressure"], run.Stored[1].Variables.Select(variable => variable.Name.Value));
        await run.ConnectStoredAsync("Boiler (copy)");
        run.PickVariable("Remove", "Level");
        await run.AnswerAsync("AnswerConfirm");
        await run.Variables.WhenIdleAsync();

        using var again = new ScreenRun(folder: folder);
        Assert.Equal(original, again.Stored[0]);
        Assert.Equal(["Pressure"], again.Stored[1].Variables.Select(variable => variable.Name.Value));
    }

    [AvaloniaFact(DisplayName = "ALERT-72 a copy has equal alerts, and a change to one connection leaves the other as it was, also after reopening")]
    public async Task DuplicatesAlerts()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.ConnectAsync();
        await run.StoreVariablesAsync(["Level"]);
        await run.StoreAlertsAsync(2, run.Stored[0].Variables[0].Id);
        await run.LeaveAsync();
        var original = run.Stored.Single();

        run.Pick("Duplicate", "Boiler");
        await run.SettleAsync();
        await run.ConnectStoredAsync("Boiler (copy)");
        run.ShowAlerts();
        Assert.Equal(["Alert 1", "Alert 2"], run.AlertTexts("AlertName"));
        run.PickAlert("Toggle", "Alert 1");
        await run.SettleAsync();

        using var again = new ScreenRun(folder: folder);
        Assert.Equal(original, again.Stored[0]);
        Assert.Equal([false, true], again.Stored[1].Alerts.OrderBy(alert => alert.Name.Value).Select(alert => alert.IsEnabled));
        Assert.All(again.Stored[1].Alerts, alert => Assert.Equal([again.Stored[1].Variables[0].Id], alert.Variables));
    }

    [AvaloniaTheory(DisplayName = "VAR-68 Remove tells how many variables go with the connection, and removes it")]
    [InlineData("en-US", 1, "1 variable will be removed too. This cannot be undone.")]
    [InlineData("en-US", 3, "3 variables will be removed too. This cannot be undone.")]
    [InlineData("pt-BR", 1, "1 variável também será removida. Isto não pode ser desfeito.")]
    [InlineData("pt-BR", 3, "3 variáveis também serão removidas. Isto não pode ser desfeito.")]
    public async Task RemovesVariables(string language, int count, string warning)
    {
        using var run = new ScreenRun(language);
        await run.StoreAsync(["Boiler"]);
        await run.StoreVariablesAsync(Enumerable.Range(1, count).Select(number => $"Variable {number}"));
        run.ViewModel.Refresh();

        run.Pick("Remove", "Boiler");
        Assert.Equal(warning, run.Question[1]);
        await run.AnswerAsync("AnswerConfirm");

        Assert.Empty(run.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-16 Remove asks with the name of the connection, and Cancel changes nothing")]
    public async Task RemoveAsks()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Boiler", "Pump");

        run.Pick("Remove", "Pump");
        Assert.Equal(["Remove \"Pump\"?", "This cannot be undone."], run.Question);
        await run.AnswerAsync("AnswerCancel");

        Assert.Equal(["Boiler", "Pump"], run.Connections);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Boiler", "Pump"], again.Connections);
    }

    [AvaloniaTheory(DisplayName = "PROF-17 a confirmed removal takes the connection out of the list, and it does not return")]
    [InlineData("Boiler")]
    [InlineData("Mill")]
    [InlineData("Pump")]
    public async Task Removes(string removed)
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Boiler", "Mill", "Pump");

        run.Pick("Remove", removed);
        await run.AnswerAsync("AnswerConfirm");

        string[] remaining = [.. new[] { "Boiler", "Mill", "Pump" }.Where(name => name != removed)];
        Assert.Equal(remaining, run.Connections);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(remaining, again.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-17 removing the only connection leaves the empty list")]
    public async Task RemovesLast()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Boiler");

        run.Pick("Remove", "Boiler");
        await run.AnswerAsync("AnswerConfirm");

        Assert.Empty(run.Connections);
        Assert.Equal(["No connection was saved yet"], run.TextsOf("NoConnection"));
        using var again = new ScreenRun(folder: folder);
        Assert.Empty(again.Connections);
    }
}
