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
