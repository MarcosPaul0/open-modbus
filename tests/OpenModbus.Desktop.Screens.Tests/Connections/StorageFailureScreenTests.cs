using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Microsoft.Data.Sqlite;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class StorageFailureScreenTests
{
    private const string NotSaved = "Not saved. The file could not be opened.";

    [AvaloniaFact(DisplayName = "PROF-23 when the write fails the modal stays open with the reason and the typed values, and the list does not change")]
    public async Task SaveFails()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Boiler", "Pump");
        File.Delete(DatabaseIn(folder));
        run.OpenEdit("Pump");
        run.Type("EditName", "Mill");
        run.Type("Unit", "99");

        await run.SaveAsync();

        Assert.True(run.IsEditing);
        Assert.Equal([NotSaved], run.TextsOf("EditorMessage"));
        Assert.Equal(("Mill", "99"), (run.Form[0], run.Form[3]));
        Assert.Equal(["Boiler", "Pump"], run.Connections);
        run.Click("CancelEdit");
        Assert.True(run.IsAsking);
    }

    [AvaloniaFact(DisplayName = "PROF-23 a copy and a removal that cannot be stored say so, and the list does not change")]
    public async Task OtherWritesFail()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Boiler", "Pump");
        File.Delete(DatabaseIn(folder));

        run.Pick("Duplicate", "Pump");
        await run.SettleAsync();
        Assert.Equal([NotSaved], run.TextsOf("Message"));

        run.Pick("Remove", "Pump");
        Assert.Empty(run.TextsOf("Message"));
        await run.AnswerAsync("AnswerConfirm");
        Assert.Equal([NotSaved], run.TextsOf("Message"));
        Assert.Equal(["Boiler", "Pump"], run.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-04 a name that another window stored meanwhile is refused next to the name")]
    public async Task OtherWindowTookName()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Boiler");
        using (var other = new ScreenRun(folder: folder))
        {
            await other.CreateAsync("Pump");
        }

        await run.CreateAsync("PUMP");

        Assert.Equal("Another connection has this name", run.ErrorOf("EditName"));
        Assert.Equal(["Boiler"], run.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-26 after a damaged configuration the application opens with an empty list, shows where the copy is and saves again")]
    public async Task ShowsCopy()
    {
        using var folder = new TemporaryFolder();
        await File.WriteAllTextAsync(DatabaseIn(folder), "damaged", TestContext.Current.CancellationToken);

        using var run = new ScreenRun(folder: folder);

        var copy = Assert.Single(Directory.GetFiles(folder.Path));
        Assert.Equal([$"The saved configuration was damaged, so the application opened without it. A copy is in {copy}"], run.TextsOf("StartupNotice"));
        Assert.Empty(run.Connections);
        await run.CreateAsync("Boiler");
        Assert.Equal(["Boiler"], run.Connections);
        Assert.Single(run.TextsOf("StartupNotice"));
    }

    [AvaloniaFact(DisplayName = "PROF-27 PROF-29 with a configuration of a newer version the reason stays on screen and saving is disabled, but the user tests a connection")]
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
        Assert.Empty(run.Connections);
        Assert.All(["Import", "ExportAll"], name => Assert.False(run.Find<Control>(name).IsEffectivelyEnabled, name));
        run.OpenNew("Mill");
        Assert.False(run.Find<Control>("Save").IsEffectivelyEnabled);

        await run.TestAsync();
        Assert.Equal(["Connection successful"], run.TextsOf("EditorMessage"));
        Assert.Equal(notice, run.TextsOf("StartupNotice"));
    }

    [AvaloniaFact(DisplayName = "PROF-28 a configuration that cannot be opened blocks saving with its own reason")]
    public void ShowsUnopenable()
    {
        using var folder = new TemporaryFolder();
        Directory.CreateDirectory(DatabaseIn(folder));

        using var run = new ScreenRun(folder: folder);

        Assert.Contains("The file could not be opened.", Assert.Single(run.TextsOf("StartupNotice")));
        run.OpenNew("Mill");
        Assert.False(run.Find<Control>("Save").IsEffectivelyEnabled);
    }

    private static string DatabaseIn(TemporaryFolder folder) => Path.Combine(folder.Path, "openmodbus.db");

    private static async Task StoreNewerVersionAsync(TemporaryFolder folder)
    {
        using (var run = new ScreenRun(folder: folder))
        {
            await run.CreateAsync("Boiler");
        }

        using var connection = new SqliteConnection($"Data Source={DatabaseIn(folder)};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version = 6";
        command.ExecuteNonQuery();
    }
}
