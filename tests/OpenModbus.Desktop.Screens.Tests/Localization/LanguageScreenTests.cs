using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Shell;
using OpenModbus.Simulator;

namespace OpenModbus.Desktop.Screens.Tests.Localization;

public sealed class LanguageScreenTests
{
    private const int Portuguese = 0;
    private const int English = 1;

    [AvaloniaTheory(DisplayName = "TCP-31 the application opens in pt-BR where the system is in Portuguese and in en-US anywhere else")]
    [InlineData("pt-BR", Portuguese, "Idioma", "Nova conexão")]
    [InlineData("pt-PT", Portuguese, "Idioma", "Nova conexão")]
    [InlineData("en-GB", English, "Language", "New connection")]
    [InlineData("de-DE", English, "Language", "New connection")]
    public void FollowsSystem(string systemLanguage, int selected, string label, string create)
    {
        using var run = new ScreenRun(systemLanguage);

        Assert.Equal(selected, run.Find<ComboBox>("Language").SelectedIndex);
        Assert.Equal([label], run.TextsOf("LanguageLabel"));
        Assert.Equal(create, run.Find<ContentControl>("NewConnection").Content);
    }

    [AvaloniaFact(DisplayName = "TCP-32 choosing the other language translates every text at once, with the message, the errors and the selections")]
    public async Task TranslatesEverything()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Type("Address", "5000");
        await run.ReadAsync();
        Assert.Equal(["Exception 02: Illegal data address"], run.TextsOf("Message"));
        run.Type("Quantity", "0");
        await run.ReadAsync();
        var english = AllTexts(run);

        run.Choose("Language", Portuguese);

        Assert.Equal(["Exceção 02: Endereço de dados inválido"], run.TextsOf("Message"));
        Assert.Equal("De 1 a 125", run.ErrorOf("Quantity"));
        Assert.Equal(["Enviado: 5000"], run.TextsOf("PART_Hint"));
        Assert.Equal("Conectada", run.Find<Badge>("ConnectionState").Text);

        // These are the same words in both languages.
        string[] shared = ["Boiler", run.TextsOf("Server")[0]!, "Holding registers (FC03)", "Base 0"];
        Assert.Equal(shared.Order(), english.Intersect(AllTexts(run)).Order());
    }

    [AvaloniaFact(DisplayName = "TCP-32 the typed settings, the values read and the connection survive the change")]
    public async Task KeepsState()
    {
        using var run = new ScreenRun();
        await run.ConnectAsync();
        run.Choose("Base", 1);
        run.Type("Address", "2");
        run.Type("Quantity", "3");
        await run.ReadAsync();
        string[] fields = ["Address", "Quantity"];
        var typed = fields.Select(field => run.Find<TextBox>(field).Text).ToList();
        var rows = run.Rows;

        run.Choose("Language", Portuguese);

        Assert.Equal(typed, fields.Select(field => run.Find<TextBox>(field).Text));
        Assert.Equal((2, 1), (run.Find<ComboBox>("Area").SelectedIndex, run.Find<ComboBox>("Base").SelectedIndex));
        Assert.Equal(rows, run.Rows);
        await run.ReadAsync();
        Assert.Equal(1, run.Server.AcceptedConnections);
    }

    [AvaloniaFact(DisplayName = "TCP-32 a result already on screen keeps the Unit ID and the timeout of its test")]
    public async Task TranslatesTestResult()
    {
        using var run = new ScreenRun("pt-BR");
        run.OpenNew();
        run.Type("Timeout", "100");
        run.Server.StaySilent();
        await run.ClickAndTimeOutAsync("Test", 100);
        Assert.Equal(["Conectado, mas o Unit ID 1 não respondeu em 100 ms"], run.TextsOf("EditorMessage"));
        run.Type("Unit", "77");

        run.Choose("Language", English);

        Assert.Equal(["Connected, but Unit ID 1 did not answer within 100 ms"], run.TextsOf("EditorMessage"));
    }

    [AvaloniaTheory(DisplayName = "PROF-21 the chosen language returns, whatever the language of the system is, also when the window closes at once")]
    [InlineData("en-US", Portuguese, "Idioma")]
    [InlineData("pt-BR", English, "Language")]
    public void RemembersChoice(string systemLanguage, int chosen, string label)
    {
        using var folder = new TemporaryFolder();
        using (var run = new ScreenRun(systemLanguage, folder))
        {
            run.Choose("Language", chosen);
            run.Window.Close();
        }

        using var again = new ScreenRun(systemLanguage, folder);

        Assert.Equal(chosen, again.Find<ComboBox>("Language").SelectedIndex);
        Assert.Equal([label], again.TextsOf("LanguageLabel"));
    }

    [AvaloniaFact(DisplayName = "PROF-21 a language that was not chosen is not stored, so the application still follows the system")]
    public async Task StoresOnlyChoice()
    {
        using var folder = new TemporaryFolder();
        using (var run = new ScreenRun("en-US", folder))
        {
            await run.CreateAsync("Boiler");
        }

        using var again = new ScreenRun("pt-BR", folder);

        Assert.Equal(["Idioma"], again.TextsOf("LanguageLabel"));
    }

    [AvaloniaFact(DisplayName = "PROF-23 a language that cannot be stored changes the window, and the user is told")]
    public async Task TellsWhenNotStored()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        File.Delete(Path.Combine(run.Folder.Path, "openmodbus.db"));

        run.Choose("Language", Portuguese);
        await ((MainWindowViewModel)run.Window.DataContext!).WhenLanguageIsStoredAsync();

        Assert.Equal(["Idioma"], run.TextsOf("LanguageLabel"));
        Assert.Equal(["Não foi salvo. Não foi possível abrir o arquivo."], run.TextsOf("Message"));
    }

    /// <summary>The visible words of the window, without the typed values and the names of the languages.</summary>
    private static List<string> AllTexts(ScreenRun run) =>
        [.. run.Window.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.IsEffectivelyVisible
                && text.Text is { } shown
                && shown.Any(char.IsLetter)
                && text.FindAncestorOfType<TextBox>() is null
                && text.FindAncestorOfType<ComboBox>()?.Name != "Language")
            .Select(text => text.Text!)
            .Distinct()];
}
