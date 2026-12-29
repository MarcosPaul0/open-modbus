using Avalonia.Headless.XUnit;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ExportAndImportScreenTests
{
    [AvaloniaFact(DisplayName = "PROF-30 PROF-39 a profile exported, removed and imported returns alone with the same settings")]
    public async Task MovesOneProfile()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateProfilesAsync("Boiler", "Pump: 1/2");
        run.Type("Timeout", "2500");
        await run.SaveAsync();
        var form = run.Form;
        run.Files.Choice = Path.Combine(folder.Path, "pump.json");

        run.Pick("Export");
        await run.WritesAsync();
        Assert.Equal(["Profiles exported: 1"], run.TextsOf("Message"));
        Assert.Equal("Pump_ 1_2.json", run.Files.SuggestedName);

        run.Pick("Remove");
        await run.AnswerAsync("AnswerConfirm");
        run.Pick("Import");
        await run.WritesAsync();

        Assert.Equal(["Profiles imported: 1"], run.TextsOf("Message"));
        Assert.Equal(["Boiler", "Pump: 1/2"], run.Profiles);
        run.ChooseProfile("Pump: 1/2");
        Assert.Equal(form, run.Form);
    }

    [AvaloniaFact(DisplayName = "PROF-31 PROF-34 every profile is exported, and another computer imports and stores them all")]
    public async Task MovesEveryProfile()
    {
        using var folder = new TemporaryFolder();
        var file = Path.Combine(folder.Path, "all.json");
        using (var run = new ScreenRun())
        {
            await run.CreateProfilesAsync("Boiler", "Mill", "Pump");
            run.Files.Choice = file;
            run.Pick("ExportAll");
            await run.WritesAsync();
            Assert.Equal(["Profiles exported: 3"], run.TextsOf("Message"));
        }

        using var other = new ScreenRun(folder: folder);
        other.Files.Choice = file;
        other.Pick("Import");
        await other.WritesAsync();

        Assert.Equal(["Profiles imported: 3"], other.TextsOf("Message"));
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Boiler", "Mill", "Pump"], again.Profiles);
    }

    [AvaloniaFact(DisplayName = "PROF-34 PROF-35 importing repeated names numbers them and changes neither the old profiles, the form, the selection nor the connection")]
    public async Task KeepsWhatExists()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateProfilesAsync("Boiler");
        run.Files.Choice = Path.Combine(folder.Path, "boiler.json");
        run.Pick("Export");
        await run.WritesAsync();
        run.Type("Unit", "50");
        await run.SaveAsync();
        await run.ReadAsync();
        run.Type("Timeout", "7777");
        var form = run.Form;

        run.Pick("Import");
        await run.WritesAsync();
        run.Pick("Import");
        await run.WritesAsync();

        Assert.Equal(["Boiler", "Boiler (2)", "Boiler (3)"], run.Profiles);
        Assert.False(run.IsAsking);
        Assert.Equal(form, run.Form);
        Assert.Equal("Boiler", run.SelectedProfile);
        Assert.Equal(10, run.Rows.Count);
        Assert.Equal("Connected", run.Find<Badge>("ConnectionState").Text);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(("Boiler", "50"), (again.Form[0], again.Form[3]));
        again.ChooseProfile("Boiler (2)");
        Assert.Equal("1", again.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-35 a name repeated inside the file, in any case, is numbered too")]
    public async Task NumbersInsideFile()
    {
        using var run = new ScreenRun();
        run.Files.Choice = await WriteAsync(run.Folder, Profile("Pump"), Profile("PUMP"), Profile("Pump (2)"));

        run.Pick("Import");
        await run.WritesAsync();

        Assert.Equal(["Pump", "PUMP (2)", "Pump (2) (2)"], run.Profiles.Order(StringComparer.OrdinalIgnoreCase));
    }

    [AvaloniaTheory(DisplayName = "PROF-36 a file that cannot be used imports nothing and shows its own reason")]
    [InlineData(null, "The file could not be opened")]
    [InlineData("{}", "This is not a file of OpenModbus profiles")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 2 }""", "A newer version of the application exported this file")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [] }""", "The file has no profile")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [{ "name": "Pump", "type": "tcp" }] }""", "Profile 1 of the file, \"Pump\", is invalid")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [{ "type": "tcp" }] }""", "Profile 1 of the file is invalid")]
    public async Task RefusesFile(string? content, string reason)
    {
        using var run = new ScreenRun();
        run.Files.Choice = Path.Combine(run.Folder.Path, "file.json");
        if (content is not null)
        {
            await File.WriteAllTextAsync(run.Files.Choice, content, TestContext.Current.CancellationToken);
        }

        run.Pick("Import");
        await run.WritesAsync();

        Assert.Equal([$"Nothing was imported. {reason}."], run.TextsOf("Message"));
        Assert.Empty(run.Profiles);
    }

    [AvaloniaFact(DisplayName = "PROF-36 one invalid profile keeps the valid ones of its file out too")]
    public async Task ImportsAllOrNothing()
    {
        using var run = new ScreenRun();
        run.Files.Choice = await WriteAsync(run.Folder, Profile("Pump"), Profile("Mill").Replace("502", "0"));

        run.Pick("Import");
        await run.WritesAsync();

        Assert.Equal(["Nothing was imported. Profile 2 of the file, \"Mill\", is invalid."], run.TextsOf("Message"));
        Assert.Empty(run.Profiles);
    }

    [AvaloniaFact(DisplayName = "PROF-23 profiles that cannot be stored are not imported, and the user is told why")]
    public async Task ImportCannotBeStored()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        run.Files.Choice = await WriteAsync(run.Folder, Profile("Pump"));
        File.Delete(Path.Combine(run.Folder.Path, "openmodbus.db"));

        run.Pick("Import");
        await run.WritesAsync();

        Assert.Equal(["Nothing was imported. The file could not be opened."], run.TextsOf("Message"));
        Assert.Equal(["Boiler"], run.Profiles);
    }

    [AvaloniaFact(DisplayName = "PROF-32 the exports are disabled without a stored profile, and the one of the selected profile also for a new one")]
    public async Task ExportsNeedProfiles()
    {
        using var run = new ScreenRun();
        Assert.Equal(["Import"], run.EnabledActions());

        await run.CreateProfilesAsync("Boiler");
        Assert.Equal(["Duplicate", "Remove", "Export", "ExportAll", "Import"], run.EnabledActions());

        run.Click("NewProfile");
        Assert.Equal(["ExportAll", "Import"], run.EnabledActions());
    }

    [AvaloniaTheory(DisplayName = "PROF-33 an export that fails says why")]
    [InlineData("Export")]
    [InlineData("ExportAll")]
    public async Task ExportFails(string action)
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        run.Files.Choice = Path.Combine(run.Folder.Path, "missing", "file.json");

        run.Pick(action);
        await run.WritesAsync();

        Assert.Equal(["Not exported. The file could not be opened."], run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "PROF-33 PROF-36 a system with no file picker is a reason too")]
    public async Task NoFilePicker()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        run.Files.IsUnavailable = true;

        run.Pick("Export");
        await run.WritesAsync();
        Assert.Equal(["Not exported. The system could not offer a file of this computer."], run.TextsOf("Message"));

        run.Pick("Import");
        await run.WritesAsync();
        Assert.Equal(["Nothing was imported. The system could not offer a file of this computer."], run.TextsOf("Message"));
    }

    [AvaloniaTheory(DisplayName = "PROF-38 closing the file picker changes nothing and shows no error, also after pending changes were given up")]
    [InlineData("Export")]
    [InlineData("ExportAll")]
    [InlineData("Import")]
    public async Task PickerClosed(string action)
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        run.Type("Unit", "99");
        var form = run.Form;

        run.Pick(action);
        if (action != "Import")
        {
            await run.AnswerAsync("AnswerDiscard");
        }

        await run.WritesAsync();

        Assert.Empty(run.TextsOf("Message"));
        Assert.Equal(form, run.Form);
        Assert.Equal(["Boiler"], run.Profiles);
        Assert.Equal(["openmodbus.db"], Directory.GetFiles(run.Folder.Path).Select(Path.GetFileName));
    }

    [AvaloniaTheory(DisplayName = "PROF-11 an export asks about pending changes, and the file has what the answer leaves stored")]
    [InlineData("Export", "AnswerConfirm", "99")]
    [InlineData("Export", "AnswerDiscard", "1")]
    [InlineData("ExportAll", "AnswerConfirm", "99")]
    [InlineData("ExportAll", "AnswerDiscard", "1")]
    public async Task ExportAsks(string action, string answer, string unit)
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        run.Type("Unit", "99");
        run.Files.Choice = Path.Combine(run.Folder.Path, "file.json");

        run.Pick(action);
        Assert.Equal(["Save the changes?"], run.TextsOf("PART_Title"));
        await run.AnswerAsync(answer);

        Assert.Contains($"\"unitId\": {unit},", await File.ReadAllTextAsync(run.Files.Choice, TestContext.Current.CancellationToken));
        Assert.Equal(unit, run.Form[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-13 cancelling the question of an export writes no file")]
    public async Task ExportCancelled()
    {
        using var run = new ScreenRun();
        await run.CreateProfilesAsync("Boiler");
        run.Type("Unit", "99");
        run.Files.Choice = Path.Combine(run.Folder.Path, "file.json");

        run.Pick("Export");
        await run.AnswerAsync("AnswerCancel");

        Assert.False(File.Exists(run.Files.Choice));
        Assert.Equal("99", run.Form[3]);
    }

    private static string Profile(string name) =>
        $$"""{ "name": "{{name}}", "type": "tcp", "host": "plc.local", "port": 502, "unitId": 1, "timeoutMs": 1000 }""";

    private static async Task<string> WriteAsync(TemporaryFolder folder, params string[] profiles)
    {
        var path = Path.Combine(folder.Path, "file.json");
        var content = $$"""{ "format": "openmodbus-profiles", "version": 1, "profiles": [{{string.Join(",", profiles)}}] }""";
        await File.WriteAllTextAsync(path, content, TestContext.Current.CancellationToken);
        return path;
    }
}
