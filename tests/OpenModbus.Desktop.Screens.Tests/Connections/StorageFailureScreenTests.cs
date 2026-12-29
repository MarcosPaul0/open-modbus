using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Microsoft.Data.Sqlite;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class StorageFailureScreenTests
{
    private const string NotSaved = "Not saved. The file could not be opened.";

    [AvaloniaFact(DisplayName = "PROF-23 when the write fails the user is told why, the typed values stay pending and the list does not change")]
    public async Task SaveFails()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateProfilesAsync("Boiler", "Pump");
        File.Delete(DatabaseIn(folder));
        run.Type("ProfileName", "Mill");
        run.Type("Unit", "99");

        await run.SaveAsync();

        Assert.Equal([NotSaved], run.TextsOf("Message"));
        Assert.Equal(["Boiler", "Pump"], run.Profiles);
        Assert.Equal(("Mill", "99"), (run.Form[0], run.Form[3]));
        run.Click("NewProfile");
        Assert.True(run.IsAsking);
        await run.AnswerAsync("AnswerConfirm");
        Assert.Equal([NotSaved], run.TextsOf("Message"));
        Assert.Equal("Mill", run.Form[0]);
    }

    [AvaloniaFact(DisplayName = "PROF-23 a copy, a removal and a selection that cannot be stored say so")]
    public async Task OtherWritesFail()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateProfilesAsync("Boiler", "Pump");
        File.Delete(DatabaseIn(folder));

        run.Pick("Duplicate");
        await run.WritesAsync();
        Assert.Equal([NotSaved], run.TextsOf("Message"));
        Assert.Equal("Pump", run.SelectedProfile);

        run.Pick("Remove");
        await run.AnswerAsync("AnswerConfirm");
        Assert.Equal([NotSaved], run.TextsOf("Message"));
        Assert.Equal(["Boiler", "Pump"], run.Profiles);

        run.ChooseProfile("Boiler");
        await run.WritesAsync();
        Assert.Equal([NotSaved], run.TextsOf("Message"));
        Assert.Equal("Boiler", run.SelectedProfile);
        Assert.Equal("Boiler", run.Form[0]);
    }

    [AvaloniaFact(DisplayName = "PROF-04 a name that another window stored meanwhile is refused next to the name")]
    public async Task OtherWindowTookName()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateProfilesAsync("Boiler");
        using (var other = new ScreenRun(folder: folder))
        {
            await other.CreateProfilesAsync("Pump");
        }

        await run.CreateProfilesAsync("PUMP");

        Assert.Equal("Another profile has this name", run.ErrorOf("ProfileName"));
        Assert.Equal(["Boiler"], run.Profiles);
    }

    [AvaloniaFact(DisplayName = "PROF-26 after a damaged configuration the application opens with no profile, shows where the copy is and saves again")]
    public async Task ShowsCopy()
    {
        using var folder = new TemporaryFolder();
        await File.WriteAllTextAsync(DatabaseIn(folder), "damaged", TestContext.Current.CancellationToken);

        using var run = new ScreenRun(folder: folder);

        var copy = Assert.Single(Directory.GetFiles(folder.Path));
        Assert.Equal([$"The saved configuration was damaged, so the application opened without it. A copy is in {copy}"], run.TextsOf("StartupNotice"));
        Assert.Empty(run.Profiles);
        await run.CreateProfilesAsync("Boiler");
        Assert.Equal(["Boiler"], run.Profiles);
        Assert.Single(run.TextsOf("StartupNotice"));
    }

    [AvaloniaFact(DisplayName = "PROF-27 PROF-29 with a configuration of a newer version the reason stays on screen and saving is disabled, but the user tests and reads")]
    public async Task BlocksSaving()
    {
        using var folder = new TemporaryFolder();
        await StoreNewerVersionAsync(folder);
        using var run = new ScreenRun(folder: folder);
        string[] notice =
        [
            "The saved configuration cannot be used. A newer version of the application saved this file. "
            + "It was left as it is, and nothing can be saved until the application opens again.",
        ];

        Assert.Equal(notice, run.TextsOf("StartupNotice"));
        Assert.Empty(run.Profiles);
        run.Describe("Mill");
        Assert.False(run.Find<Control>("Save").IsEffectivelyEnabled);
        Assert.Empty(run.EnabledActions());

        await run.TestAsync();
        Assert.Equal(["Connection successful"], run.TextsOf("Message"));
        await run.ReadAsync();
        Assert.Equal(10, run.Rows.Count);
        Assert.Equal(notice, run.TextsOf("StartupNotice"));
    }

    [AvaloniaFact(DisplayName = "PROF-12 PROF-27 while saving is disabled the answer Save keeps the window open and shows the reason")]
    public async Task SaveOnClosingWhileBlocked()
    {
        using var folder = new TemporaryFolder();
        await StoreNewerVersionAsync(folder);
        using var run = new ScreenRun(folder: folder);
        run.Describe("Mill");

        run.Window.Close();
        await run.AnswerAsync("AnswerConfirm");

        Assert.True(run.Window.IsVisible);
        Assert.Equal(["Not saved. A newer version of the application saved this file."], run.TextsOf("Message"));
        Assert.Equal("Mill", run.Form[0]);
    }

    [AvaloniaFact(DisplayName = "PROF-28 a configuration that cannot be opened blocks saving with its own reason")]
    public void ShowsUnopenable()
    {
        using var folder = new TemporaryFolder();
        Directory.CreateDirectory(DatabaseIn(folder));

        using var run = new ScreenRun(folder: folder);

        Assert.Contains("The file could not be opened.", Assert.Single(run.TextsOf("StartupNotice")));
        Assert.False(run.Find<Control>("Save").IsEffectivelyEnabled);
    }

    private static string DatabaseIn(TemporaryFolder folder) => Path.Combine(folder.Path, "openmodbus.db");

    private static async Task StoreNewerVersionAsync(TemporaryFolder folder)
    {
        using (var run = new ScreenRun(folder: folder))
        {
            await run.CreateProfilesAsync("Boiler");
        }

        using var connection = new SqliteConnection($"Data Source={DatabaseIn(folder)};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version = 2";
        command.ExecuteNonQuery();
    }
}
