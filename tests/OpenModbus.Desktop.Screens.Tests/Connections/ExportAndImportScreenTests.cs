using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Screens.Tests.Connections;

public sealed class ExportAndImportScreenTests
{
    [AvaloniaFact(DisplayName = "PROF-30 PROF-39 a connection exported, removed and imported returns alone with the same settings")]
    public async Task MovesOneProfile()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Boiler", "Pump: 1/2");
        run.OpenEdit("Pump: 1/2");
        run.Type("Timeout", "2500");
        await run.SaveAsync();
        var form = run.FormOf("Pump: 1/2");
        run.Files.Choice = Path.Combine(folder.Path, "pump.json");

        run.Pick("Export", "Pump: 1/2");
        await run.SettleAsync();
        Assert.Equal(["Connections exported: 1"], run.TextsOf("Message"));
        Assert.Equal("Pump_ 1_2.json", run.Files.SuggestedName);

        run.Pick("Remove", "Pump: 1/2");
        await run.AnswerAsync("AnswerConfirm");
        run.Pick("Import");
        await run.SettleAsync();

        Assert.Equal(["Connections imported: 1"], run.TextsOf("Message"));
        Assert.Equal(["Boiler", "Pump: 1/2"], run.Connections);
        Assert.Equal(form, run.FormOf("Pump: 1/2"));
    }

    [AvaloniaFact(DisplayName = "ALERT-73 a connection exported and imported has equal alerts, that work, and keeps them after reopening")]
    public async Task MovesAlerts()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.ConnectAsync(timeout: "60000");
        await run.StoreCoilAsync("Pump", 1);
        run.Server.Set(1, 1, 1);
        await run.LeaveAsync();
        await run.ConnectStoredAsync();
        run.ShowAlerts();
        run.OpenNewAlert("Pump on", variable: 0);
        await run.SaveAlertAsync();
        run.PickCommunication("Toggle");
        await run.SettleAsync();
        await run.LeaveAsync();
        run.Files.Choice = Path.Combine(folder.Path, "boiler.json");
        run.Pick("Export", "Boiler");
        await run.SettleAsync();
        run.Pick("Import");
        await run.SettleAsync();

        await run.ConnectStoredAsync("Boiler (2)");
        run.ShowAlerts();
        await run.UntilAsync(() => run.TextsOf("EventConnection").Contains("Boiler (2)"));
        Assert.Equal(["Pump on"], run.AlertTexts("AlertName"));

        using var again = new ScreenRun(folder: folder);
        var imported = again.Stored[1];
        Assert.Equal([imported.Variables[0].Id], Assert.Single(imported.Alerts).Variables);
        Assert.False(imported.Communication.IsEnabled);
    }

    [AvaloniaFact(DisplayName = "PROF-31 PROF-34 every connection is exported, and another computer imports and stores them all")]
    public async Task MovesEveryProfile()
    {
        using var folder = new TemporaryFolder();
        var file = Path.Combine(folder.Path, "all.json");
        using (var run = new ScreenRun())
        {
            await run.CreateAsync("Boiler", "Mill", "Pump");
            run.Files.Choice = file;
            run.Pick("ExportAll");
            await run.SettleAsync();
            Assert.Equal(["Connections exported: 3"], run.TextsOf("Message"));
        }

        using var other = new ScreenRun(folder: folder);
        other.Files.Choice = file;
        other.Pick("Import");
        await other.SettleAsync();

        Assert.Equal(["Connections imported: 3"], other.TextsOf("Message"));
        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Boiler", "Mill", "Pump"], again.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-34 PROF-35 importing repeated names numbers them and changes none of the old ones")]
    public async Task KeepsWhatExists()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.CreateAsync("Boiler");
        run.Files.Choice = Path.Combine(folder.Path, "boiler.json");
        run.Pick("Export", "Boiler");
        await run.SettleAsync();
        run.OpenEdit("Boiler");
        run.Type("Unit", "50");
        await run.SaveAsync();

        run.Pick("Import");
        await run.SettleAsync();
        run.Pick("Import");
        await run.SettleAsync();

        Assert.Equal(["Boiler", "Boiler (2)", "Boiler (3)"], run.Connections);
        using var again = new ScreenRun(folder: folder);
        Assert.Equal("50", again.FormOf("Boiler")[3]);
        Assert.Equal("1", again.FormOf("Boiler (2)")[3]);
        Assert.Equal("1", again.FormOf("Boiler (3)")[3]);
    }

    [AvaloniaFact(DisplayName = "PROF-35 a name repeated inside the file, in any case, is numbered too")]
    public async Task NumbersInsideFile()
    {
        using var run = new ScreenRun();
        run.Files.Choice = await WriteAsync(run.Folder, Profile("Pump"), Profile("PUMP"), Profile("Pump (2)"));

        run.Pick("Import");
        await run.SettleAsync();

        Assert.Equal(["Pump", "PUMP (2)", "Pump (2) (2)"], run.Connections.Order(StringComparer.OrdinalIgnoreCase));
    }

    [AvaloniaFact(DisplayName = "VAR-63 VAR-65 an imported connection has equal variables, and the ones that exist stay as they were")]
    public async Task ImportsVariables()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        await run.StoreAsync(["Boiler"]);
        await run.StoreVariablesAsync(["Level", "Pressure"]);
        run.ViewModel.Refresh();
        run.Files.Choice = Path.Combine(folder.Path, "boiler.json");
        run.Pick("Export", "Boiler");
        await run.SettleAsync();
        await run.StoreVariablesAsync(["Added later"]);
        var before = run.Stored.Single();

        run.Pick("Import");
        await run.SettleAsync();

        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Boiler", "Boiler (2)"], again.Stored.Select(connection => connection.Name.Value));
        Assert.Equal(before, again.Stored[0]);
        Assert.Equal(["Level", "Pressure"], again.Stored[1].Variables.Select(variable => variable.Name.Value));
        Assert.Empty(before.Variables.Select(variable => variable.Id).Intersect(again.Stored[1].Variables.Select(variable => variable.Id)));
        Assert.Equal(run.Stored, again.Stored);
    }

    [AvaloniaFact(DisplayName = "PLAN-53 PLAN-56 a duplicated and an imported connection have the same interval, options and intervals of variables, also after reopening")]
    public async Task TakesReadingAlong()
    {
        using var folder = new TemporaryFolder();
        using var run = new ScreenRun(folder: folder);
        var reading = new ReadingOptions(ReadInterval.Create(2500).Value!, Grouping.Create(isOn: false, 7, 20, 16).Value!);
        await run.ConnectAsync(reading: reading);
        await run.StoreTextAsync("Label", registers: 20, isObserved: true, interval: 5000);
        await run.StoreVariablesAsync(["Level"]);
        await run.LeaveAsync();
        run.ViewModel.Refresh();
        run.Files.Choice = Path.Combine(folder.Path, "boiler.json");

        run.Pick("Export", "Boiler");
        await run.SettleAsync();
        run.Pick("Duplicate", "Boiler");
        await run.SettleAsync();
        run.Pick("Import");
        await run.SettleAsync();

        using var again = new ScreenRun(folder: folder);
        Assert.Equal(["Boiler", "Boiler (2)", "Boiler (copy)"], again.Stored.Select(connection => connection.Name.Value));
        Assert.All(again.Stored, connection =>
        {
            Assert.Equal(reading, connection.Reading);
            Assert.Equal([5000, null], connection.Variables.Select(variable => variable.Interval?.Value));
        });
    }

    [AvaloniaFact(DisplayName = "PLAN-55 a variable larger than the limit of its connection keeps every connection of the file out")]
    public async Task RefusesLargerVariable()
    {
        using var run = new ScreenRun();
        await run.StoreAsync(["Boiler"]);
        await run.StoreTextAsync("Label", registers: 20, isObserved: true);
        run.ViewModel.Refresh();
        run.Files.Choice = Path.Combine(run.Folder.Path, "boiler.json");
        run.Pick("ExportAll");
        await run.SettleAsync();
        var exported = await File.ReadAllTextAsync(run.Files.Choice, TestContext.Current.CancellationToken);
        Assert.Contains("\"maxRegisters\": 125", exported);
        await File.WriteAllTextAsync(run.Files.Choice, exported.Replace("\"maxRegisters\": 125", "\"maxRegisters\": 19"), TestContext.Current.CancellationToken);

        run.Pick("Import");
        await run.SettleAsync();

        Assert.Equal(["Nothing was imported. Connection 1 of the file, \"Boiler\", is invalid."], run.TextsOf("Message"));
        Assert.Single(run.Stored);
    }

    [AvaloniaFact(DisplayName = "VAR-66 an invalid variable keeps every connection of the file out, and its connection is named")]
    public async Task RefusesInvalidVariable()
    {
        using var run = new ScreenRun();
        run.Files.Choice = Path.Combine(run.Folder.Path, "file.json");
        var content = $$"""{ "format": "openmodbus-profiles", "version": 2, "profiles": [{{Profile("Pump")}},{{Profile("Mill").Replace("}", ", \"variables\": [{ \"name\": \"Level\" }] }")}}] }""";
        await File.WriteAllTextAsync(run.Files.Choice, content, TestContext.Current.CancellationToken);

        run.Pick("Import");
        await run.SettleAsync();

        Assert.Equal(["Nothing was imported. Connection 2 of the file, \"Mill\", is invalid."], run.TextsOf("Message"));
        Assert.Empty(run.Stored);
    }

    [AvaloniaTheory(DisplayName = "PROF-36 a file that cannot be used imports nothing and shows its own reason")]
    [InlineData(null, "The file could not be opened")]
    [InlineData("{}", "This is not a file of OpenModbus connections")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 6 }""", "A newer version of the application exported this file")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [] }""", "The file has no connection")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [{ "name": "Pump", "type": "tcp" }] }""", "Connection 1 of the file, \"Pump\", is invalid")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [{ "type": "tcp" }] }""", "Connection 1 of the file is invalid")]
    public async Task RefusesFile(string? content, string reason)
    {
        using var run = new ScreenRun();
        run.Files.Choice = Path.Combine(run.Folder.Path, "file.json");
        if (content is not null)
        {
            await File.WriteAllTextAsync(run.Files.Choice, content, TestContext.Current.CancellationToken);
        }

        run.Pick("Import");
        await run.SettleAsync();

        Assert.Equal([$"Nothing was imported. {reason}."], run.TextsOf("Message"));
        Assert.Empty(run.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-36 one invalid connection keeps the valid ones of its file out too")]
    public async Task ImportsAllOrNothing()
    {
        using var run = new ScreenRun();
        run.Files.Choice = await WriteAsync(run.Folder, Profile("Pump"), Profile("Mill").Replace("502", "0"));

        run.Pick("Import");
        await run.SettleAsync();

        Assert.Equal(["Nothing was imported. Connection 2 of the file, \"Mill\", is invalid."], run.TextsOf("Message"));
        Assert.Empty(run.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-23 connections that cannot be stored are not imported, and the user is told why")]
    public async Task ImportCannotBeStored()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        run.Files.Choice = await WriteAsync(run.Folder, Profile("Pump"));
        File.Delete(Path.Combine(run.Folder.Path, "openmodbus.db"));

        run.Pick("Import");
        await run.SettleAsync();

        Assert.Equal(["Nothing was imported. The file could not be opened."], run.TextsOf("Message"));
        Assert.Equal(["Boiler"], run.Connections);
    }

    [AvaloniaFact(DisplayName = "PROF-32 Export all is disabled while no connection is saved")]
    public async Task ExportAllNeedsConnections()
    {
        using var run = new ScreenRun();
        Assert.False(run.Find<Control>("ExportAll").IsEffectivelyEnabled);

        await run.CreateAsync("Boiler");
        Assert.True(run.Find<Control>("ExportAll").IsEffectivelyEnabled);

        run.Pick("Remove", "Boiler");
        await run.AnswerAsync("AnswerConfirm");
        Assert.False(run.Find<Control>("ExportAll").IsEffectivelyEnabled);
    }

    [AvaloniaTheory(DisplayName = "PROF-33 an export that fails says why")]
    [InlineData("Export")]
    [InlineData("ExportAll")]
    public async Task ExportFails(string action)
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        run.Files.Choice = Path.Combine(run.Folder.Path, "missing", "file.json");

        run.Pick(action, action == "Export" ? "Boiler" : null);
        await run.SettleAsync();

        Assert.Equal(["Not exported. The file could not be opened."], run.TextsOf("Message"));
    }

    [AvaloniaFact(DisplayName = "PROF-33 PROF-36 a system with no file picker is a reason too")]
    public async Task NoFilePicker()
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");
        run.Files.IsUnavailable = true;

        run.Pick("Export", "Boiler");
        await run.SettleAsync();
        Assert.Equal(["Not exported. The system could not offer a file of this computer."], run.TextsOf("Message"));

        run.Pick("Import");
        await run.SettleAsync();
        Assert.Equal(["Nothing was imported. The system could not offer a file of this computer."], run.TextsOf("Message"));
    }

    [AvaloniaTheory(DisplayName = "PROF-38 closing the file picker changes nothing and shows no error")]
    [InlineData("Export")]
    [InlineData("ExportAll")]
    [InlineData("Import")]
    public async Task PickerClosed(string action)
    {
        using var run = new ScreenRun();
        await run.CreateAsync("Boiler");

        run.Pick(action, action == "Export" ? "Boiler" : null);
        await run.SettleAsync();

        Assert.Empty(run.TextsOf("Message"));
        Assert.Equal(["Boiler"], run.Connections);
        Assert.Equal(["openmodbus.db"], Directory.GetFiles(run.Folder.Path).Select(Path.GetFileName));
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
