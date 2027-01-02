using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class StoredConfigurationTests : StoreTestBase
{
    [Fact(DisplayName = "PROF-24 the profiles are the same when another run of the application opens the database")]
    public async Task KeepsProfile()
    {
        var boiler = Profile("Caldeira Nº 2", "fe80::1", 1502, 0, 60000);
        var pump = Profile("Pump", "plc.local", 502, 255, 100);
        Assert.Null(await Open().WriteAsync(new() { Put = [boiler, pump] }, Token));

        var loaded = Assert.IsType<LoadOutcome.Loaded>(await Open().LoadAsync(Token));

        Assert.Equal([boiler, pump], loaded.Profiles.OrderBy(profile => profile.Name.Value));
    }

    [Fact(DisplayName = "PROF-24 BACK-47 the configuration is a SQLite database with format version 6, a profile of type tcp and nothing else in the folder")]
    public async Task HasFormatVersion()
    {
        await Open().WriteAsync(new() { Put = [Profile("Pump")] }, Token);

        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
        Assert.Equal(6L, Query("PRAGMA user_version"));
        Assert.Equal("tcp", Query("SELECT type FROM profile"));
    }

    [Fact(DisplayName = "PROF-24 the configuration of the user is in the application data folder of the operating system")]
    public void IsInUserFolder()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var data = OperatingSystem.IsWindows() ? Environment.GetEnvironmentVariable("APPDATA")!
            : OperatingSystem.IsMacOS() ? Path.Combine(home, "Library", "Application Support")
            : Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } configured ? configured : Path.Combine(home, ".config");

        Assert.Equal(Path.Combine(data, "OpenModbus"), ConfigurationFolder.OfUser.Path);
    }

    [Fact(DisplayName = "PROF-25 without a configuration nothing is loaded and nothing is created")]
    public async Task StartsEmpty()
    {
        Assert.IsType<LoadOutcome.Empty>(await Open().LoadAsync(Token));

        Assert.Empty(Directory.GetFileSystemEntries(Folder.Path));
    }

    [Fact(DisplayName = "PROF-02 saving a stored profile again replaces it")]
    public async Task ReplacesProfile()
    {
        var pump = Profile("Pump");
        await Open().WriteAsync(new() { Put = [pump] }, Token);
        var renamed = Profile("Old pump", "10.0.0.9") with { Id = pump.Id };

        await Open().WriteAsync(new() { Put = [renamed] }, Token);

        Assert.Equal([renamed], Assert.IsType<LoadOutcome.Loaded>(await Open().LoadAsync(Token)).Profiles);
    }

    [Fact(DisplayName = "PROF-20 PROF-21 a database that still remembers a selected profile opens, changes and opens again")]
    public async Task OpensFirstDatabases()
    {
        var pump = Profile("Pump");
        await Open().WriteAsync(new() { Put = [pump], Language = Language.English }, Token);
        Query($"""
            DROP TABLE preference;
            CREATE TABLE preference (
              id INTEGER PRIMARY KEY CHECK (id = 1),
              selected_profile TEXT REFERENCES profile(id) ON DELETE SET NULL,
              language TEXT,
              open_profile TEXT REFERENCES profile (id) ON DELETE SET NULL,
              told_background INTEGER NOT NULL DEFAULT 0) STRICT;
            INSERT INTO preference (id, selected_profile, language) VALUES (1, (SELECT id FROM profile), 'pt-BR');
            """);

        var loaded = Assert.IsType<LoadOutcome.Loaded>(await Open().LoadAsync(Token));
        Assert.Equal((Language.BrazilianPortuguese, pump), (loaded.Language, Assert.Single(loaded.Profiles)));

        var mill = Profile("Mill");
        Assert.Null(await Open().WriteAsync(new() { Removed = pump.Id, Put = [mill], Language = Language.English }, Token));

        loaded = Assert.IsType<LoadOutcome.Loaded>(await Open().LoadAsync(Token));
        Assert.Equal((Language.English, mill), (loaded.Language, Assert.Single(loaded.Profiles)));
    }

    [Theory(DisplayName = "PROF-21 the language is stored without changing the profiles, and stays when they change")]
    [InlineData(Language.BrazilianPortuguese, "pt-BR")]
    [InlineData(Language.English, "en-US")]
    public async Task KeepsLanguage(Language language, string stored)
    {
        var pump = Profile("Pump");
        await Open().WriteAsync(new() { Put = [pump] }, Token);
        await Open().WriteAsync(new() { Language = language }, Token);
        await Open().WriteAsync(new() { Put = [pump with { Name = Profile("Mill").Name }] }, Token);

        var loaded = Assert.IsType<LoadOutcome.Loaded>(await Open().LoadAsync(Token));

        Assert.Equal((language, "Mill"), (loaded.Language, Assert.Single(loaded.Profiles).Name.Value));
        Assert.Equal(stored, Query("SELECT language FROM preference"));
    }
}
