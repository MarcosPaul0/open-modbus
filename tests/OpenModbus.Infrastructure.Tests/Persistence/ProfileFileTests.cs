using System.Text.Json;
using OpenModbus.Application.Configuration;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class ProfileFileTests : StoreTestBase
{
    private const string Good = """{ "name": "Pump", "type": "tcp", "host": "plc.local", "port": 502, "unitId": 1, "timeoutMs": 1000 }""";

    private readonly JsonProfileFile _file = new();

    private string FilePath => Path.Combine(Folder.Path, "profiles.json");

    [Fact(DisplayName = "PROF-39 exported profiles are read with the same names and settings")]
    public async Task RoundTrip()
    {
        var pump = Profile("Estação \"Nº 1\" 💧", "fe80::1", 65535, 0, 60000);
        var mill = Profile("Mill", "plc.local", 1, 255, 100);

        Assert.Null(await _file.WriteAsync(FilePath, [pump, mill], Token));

        var read = Assert.IsType<ProfileFileOutcome.Read>(await _file.ReadAsync(FilePath, Token));
        Assert.Equal([new(pump.Name, pump.Settings), new(mill.Name, mill.Settings)], read.Profiles);
    }

    [Fact(DisplayName = "PROF-30 the exported file is JSON with the number of its format version")]
    public async Task WritesFormat()
    {
        await _file.WriteAsync(FilePath, [Profile("Estação", "10.0.0.5", 1502, 7, 2500)], Token);

        var text = await File.ReadAllTextAsync(FilePath, Token);
        var root = JsonDocument.Parse(text).RootElement;
        Assert.Equal("openmodbus-profiles", root.GetProperty("format").GetString());
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        var profile = Assert.Single(root.GetProperty("profiles").EnumerateArray());
        Assert.Equal(
            ["name=Estação", "type=tcp", "host=10.0.0.5", "port=1502", "unitId=7", "timeoutMs=2500"],
            profile.EnumerateObject().Select(property => $"{property.Name}={property.Value}"));
        Assert.Contains("Estação", text);
    }

    [Fact(DisplayName = "PROF-33 a failed export gives the reason, keeps the file that was there and leaves nothing else behind")]
    public async Task KeepsOldFile()
    {
        var missing = Path.Combine(Folder.Path, "missing", "profiles.json");
        Assert.Equal(StorageFailure.CannotOpen, await _file.WriteAsync(missing, [Profile("Pump")], Token));

        // A folder with the name of the file lets everything happen but the last step.
        Directory.CreateDirectory(FilePath);
        Assert.NotNull(await _file.WriteAsync(FilePath, [Profile("Pump")], Token));

        Assert.Equal([FilePath], Directory.GetFileSystemEntries(Folder.Path));
    }

    [Theory(DisplayName = "PROF-36 a file that OpenModbus did not export is refused")]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{ "version": 1, "profiles": [] }""")]
    [InlineData("""{ "format": "other", "version": 1, "profiles": [] }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "profiles": [] }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": "1", "profiles": [] }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 0, "profiles": [] }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1 }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": {} }""")]
    public async Task RefusesOtherFiles(string content) => Assert.IsType<ProfileFileOutcome.NotAProfileFile>(await ReadAsync(content));

    [Theory(DisplayName = "PROF-36 a file with a property name that is no text is refused")]
    [InlineData("""{ "\ud800aaaaaaaaaaaaaaaaaaaaaaaa": 1 }""")]
    [InlineData("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [{ "\ud800aaaaaaaaaaaaaaaaaaaaaaaa": 1 }] }""")]
    public async Task RefusesInvalidPropertyName(string content) => Assert.IsNotType<ProfileFileOutcome.Read>(await ReadAsync(content));

    [Fact(DisplayName = "PROF-36 a file larger than 10 MB is refused without being read")]
    public async Task RefusesHugeFile()
    {
        await using (var stream = File.Create(FilePath))
        {
            stream.SetLength(10_000_001);
        }

        Assert.IsType<ProfileFileOutcome.NotAProfileFile>(await _file.ReadAsync(FilePath, Token));
    }

    [Fact(DisplayName = "PROF-36 a newer version, an empty list and a missing file have different reasons")]
    public async Task TellsReasonsApart()
    {
        Assert.Equal(new ProfileFileOutcome.CannotOpen(StorageFailure.CannotOpen), await _file.ReadAsync(FilePath, Token));
        Assert.IsType<ProfileFileOutcome.NewerVersion>(await ReadAsync("""{ "format": "openmodbus-profiles", "version": 2, "items": 1 }"""));
        Assert.IsType<ProfileFileOutcome.NoProfile>(await ReadAsync("""{ "format": "openmodbus-profiles", "version": 1, "profiles": [] }"""));
    }

    [Theory(DisplayName = "PROF-36 an invalid profile is named by its position, and by its name when it has one")]
    [InlineData("\"port\": 502", "\"port\": 0", "Pump")]
    [InlineData("\"port\": 502", "\"port\": \"502\"", "Pump")]
    [InlineData("\"port\": 502", "\"port\": 5.5", "Pump")]
    [InlineData("\"unitId\": 1,", "", "Pump")]
    [InlineData("\"unitId\": 1", "\"unitId\": 256", "Pump")]
    [InlineData("\"timeoutMs\": 1000", "\"timeoutMs\": 99", "Pump")]
    [InlineData("plc.local", " ", "Pump")]
    [InlineData("\"tcp\"", "\"rtu\"", "Pump")]
    [InlineData("\"Pump\"", "\" \"", null)]
    [InlineData("\"Pump\"", "7", null)]
    [InlineData("\"Pump\"", "\"\\ud83d\"", null)]
    public async Task NamesInvalidProfile(string valid, string invalid, string? name)
    {
        Assert.Contains(valid, Good);

        var outcome = await ReadAsync(FileWith(Good, Good.Replace(valid, invalid)));

        Assert.Equal(new ProfileFileOutcome.InvalidProfile(2, name), outcome);
    }

    [Fact(DisplayName = "PROF-36 something that is not a profile is invalid too, and an unknown property is not")]
    public async Task ChecksShape()
    {
        Assert.Equal(new ProfileFileOutcome.InvalidProfile(1, null), await ReadAsync(FileWith("7")));
        Assert.IsType<ProfileFileOutcome.Read>(await ReadAsync(FileWith(Good.Replace("{", "{ \"color\": 1,"))));
    }

    private static string FileWith(params string[] profiles) =>
        $$"""{ "format": "openmodbus-profiles", "version": 1, "profiles": [{{string.Join(",", profiles)}}] }""";

    private async Task<ProfileFileOutcome> ReadAsync(string content)
    {
        await File.WriteAllTextAsync(FilePath, content, Token);
        return await _file.ReadAsync(FilePath, Token);
    }
}
