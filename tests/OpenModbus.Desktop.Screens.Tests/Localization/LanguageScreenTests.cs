using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Tests.Localization;

public sealed class LanguageScreenTests
{
    private const int Portuguese = 0;
    private const int English = 1;

    [AvaloniaTheory(DisplayName = "TCP-31 the application opens in pt-BR where the system is in Portuguese and in en-US anywhere else")]
    [InlineData("pt-BR", Portuguese, "Conexões", "Configurações")]
    [InlineData("pt-PT", Portuguese, "Conexões", "Configurações")]
    [InlineData("en-GB", English, "Connections", "Settings")]
    [InlineData("de-DE", English, "Connections", "Settings")]
    public void FollowsSystem(string systemLanguage, int selected, string list, string settings)
    {
        using var run = new ScreenRun(systemLanguage);
        Assert.Equal([list], run.TextsOf("ScreenTitle"));

        run.OpenSettings();

        Assert.Equal([settings], run.TextsOf("ScreenTitle"));
        Assert.Equal(selected, run.Find<ComboBox>("Language").SelectedIndex);
    }

    [AvaloniaFact(DisplayName = "PROF-44 TCP-32 Settings shows the choice of language, which translates every text at once, and returns to the list")]
    public async Task TranslatesEverything()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        Assert.Equal(["Connection saved"], run.TextsOf("Message"));
        var englishList = AllTexts(run);
        Assert.DoesNotContain(run.Window.GetVisualDescendants().OfType<ComboBox>(), box => box.Name == "Language");
        run.OpenSettings();
        Assert.Empty(run.TextsOf("RowName"));
        var englishSettings = AllTexts(run);

        run.Choose("Language", Portuguese);

        Assert.Equal(["Configurações"], run.TextsOf("ScreenTitle"));
        Assert.Empty(englishSettings.Intersect(AllTexts(run)));
        await run.LeaveSettingsAsync();
        Assert.Equal(["Conexões"], run.TextsOf("ScreenTitle"));
        Assert.Equal(["Conexão salva"], run.TextsOf("Message"));

        // The name and the address are the same in both languages.
        Assert.Equal(new[] { "Boiler", run.TextsOf("RowServer")[0]! }.Order(), englishList.Intersect(AllTexts(run)).Order());
    }

    [AvaloniaFact(DisplayName = "TCP-32 the modal and the readings are in the chosen language")]
    public async Task TranslatesOtherScreens()
    {
        using var run = new ScreenRun();
        run.OpenSettings();
        run.Choose("Language", Portuguese);
        await run.LeaveSettingsAsync();

        run.OpenNew("Boiler");
        run.Type("Port", "0");
        await run.SaveAsync();
        Assert.Equal("De 1 a 65535", run.ErrorOf("Port"));
        run.PointToServer();
        run.Type("Timeout", "100");
        run.Server.StaySilent();
        await run.ClickAndTimeOutAsync("Test", 100);
        Assert.Equal(["Conectado, mas o Unit ID 1 não respondeu em 100 ms"], run.TextsOf("EditorMessage"));
        await run.SaveAsync();

        run.Server.Behavior = _ => Task.FromResult<Simulator.SimulatedReply>(new Simulator.SimulatedReply.Normal());
        await run.ConnectStoredAsync();
        run.ShowReading();
        run.Type("Address", "5000");
        await run.ReadAsync();
        Assert.Equal(["Exceção 02: Endereço de dados inválido"], run.TextsOf("Message"));
        Assert.Equal("Conectada", run.Find<Badge>("ConnectionState").Text);
        run.Type("Quantity", "0");
        await run.ReadAsync();
        Assert.Equal("De 1 a 125", run.ErrorOf("Quantity"));
        Assert.Equal(["Enviado: 5000"], run.TextsOf("PART_Hint"));
    }

    [AvaloniaTheory(DisplayName = "PROF-21 the chosen language returns, whatever the language of the system is, also when the window closes at once")]
    [InlineData("en-US", Portuguese, "Conexões")]
    [InlineData("pt-BR", English, "Connections")]
    public void RemembersChoice(string systemLanguage, int chosen, string title)
    {
        using var folder = new TemporaryFolder();
        using (var run = new ScreenRun(systemLanguage, folder))
        {
            run.OpenSettings();
            run.Choose("Language", chosen);
            run.Window.Close();
        }

        using var again = new ScreenRun(systemLanguage, folder);

        Assert.Equal([title], again.TextsOf("ScreenTitle"));
        again.OpenSettings();
        Assert.Equal(chosen, again.Find<ComboBox>("Language").SelectedIndex);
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

        Assert.Equal(["Conexões"], again.TextsOf("ScreenTitle"));
    }

    [AvaloniaFact(DisplayName = "PROF-23 a language that cannot be stored changes the window, and the user is told")]
    public async Task TellsWhenNotStored()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        File.Delete(Path.Combine(run.Folder.Path, "openmodbus.db"));
        run.OpenSettings();

        run.Choose("Language", Portuguese);
        await run.Settings.WhenIdleAsync();

        Assert.Equal(["Configurações"], run.TextsOf("ScreenTitle"));
        Assert.Equal(["Não foi salvo. Não foi possível abrir o arquivo."], run.TextsOf("Message"));
        await run.LeaveSettingsAsync();
        Assert.Equal(["Conexões"], run.TextsOf("ScreenTitle"));
    }

    [AvaloniaFact(DisplayName = "PROF-23 leaving the settings before the choice is stored waits, and stays once to tell that it was not")]
    public async Task TellsBeforeLeaving()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        using (var other = new SqliteConnection($"Data Source={Path.Combine(run.Folder.Path, "openmodbus.db")};Pooling=False"))
        {
            // Another program holds the database for longer than the application waits for it.
            other.Open();
            using var transaction = other.BeginTransaction(deferred: false);
            run.OpenSettings();
            run.Choose("Language", Portuguese);
            await run.LeaveSettingsAsync();
        }

        Assert.Equal(["Configurações"], run.TextsOf("ScreenTitle"));
        Assert.StartsWith("Não foi salvo.", Assert.Single(run.TextsOf("Message")));
        await run.LeaveSettingsAsync();
        Assert.Equal(["Conexões"], run.TextsOf("ScreenTitle"));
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
