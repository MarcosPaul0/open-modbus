using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class UpgradeTests : StoreTestBase
{
    private const string FirstVersion = """
        CREATE TABLE profile (
          id TEXT PRIMARY KEY, name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE,
          type TEXT NOT NULL, host TEXT NOT NULL, port INTEGER NOT NULL,
          unit_id INTEGER NOT NULL, timeout_ms INTEGER NOT NULL) STRICT;
        CREATE TABLE preference (
          id INTEGER PRIMARY KEY CHECK (id = 1),
          selected_profile TEXT REFERENCES profile(id) ON DELETE SET NULL,
          language TEXT) STRICT;
        INSERT INTO profile VALUES
          ('0f8fad5b-d9cb-469f-a165-70867728950e', 'Caldeira', 'CALDEIRA', 'tcp', '10.0.0.5', 1502, 7, 2500),
          ('7c9e6679-7425-40de-944b-e07fc1f90ae7', 'Bomba', 'BOMBA', 'tcp', 'plc.local', 502, 1, 1000);
        INSERT INTO preference VALUES (1, '7c9e6679-7425-40de-944b-e07fc1f90ae7', 'pt-BR');
        PRAGMA user_version = 1;
        """;

    private string CopyPath => Path.Combine(Folder.Path, "openmodbus.version1-20261229-150405.db");

    [Fact(DisplayName = "VAR-61 a configuration of version 1 becomes version 2 with every connection and the language, and a copy of it stays")]
    public async Task Upgrades()
    {
        Query(FirstVersion);
        var store = Create();

        AssertComplete(await store.LoadAsync(Token));

        Assert.Equal(2L, Query("PRAGMA user_version"));
        Assert.Equal([DatabasePath, CopyPath], Directory.GetFiles(Folder.Path).Order());
        Assert.Equal("1 2 1 pt-BR", In(CopyPath, "SELECT (SELECT user_version FROM pragma_user_version) || ' ' || (SELECT count(*) FROM profile) || ' ' || (SELECT count(*) FROM preference) || ' ' || (SELECT language FROM preference)"));

        // It is in use from now on, and the next opening copies nothing more.
        var level = Variable("Level");
        var owner = Assert.IsType<LoadOutcome.Loaded>(await store.LoadAsync(Token)).Profiles[0].Id;
        Assert.Null(await store.WriteAsync(new() { PutVariables = [new(owner, level)] }, Token));
        var loaded = Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token));
        Assert.Equal([level], loaded.Profiles.Single(profile => profile.Id == owner).Variables);
        Assert.Equal(2, Directory.GetFiles(Folder.Path).Length);
    }

    [Fact(DisplayName = "VAR-61 what a crash leaves in the middle of the upgrade opens as the complete previous configuration")]
    public async Task SurvivesCrash()
    {
        Query(FirstVersion);
        using var crashed = new TemporaryFolder();
        using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            connection.Open();
            Run(connection, "PRAGMA cache_size = 1");
            using var transaction = connection.BeginTransaction();

            // Enough of it to leave the memory, so that the file itself is half changed.
            Run(connection, "CREATE TABLE variable (text TEXT); PRAGMA user_version = 2; INSERT INTO variable SELECT hex(randomblob(2000)) FROM pragma_function_list");

            // The files as they are now are what a process that ends here leaves behind.
            foreach (var file in Directory.GetFiles(Folder.Path))
            {
                File.Copy(file, Path.Combine(crashed.Path, Path.GetFileName(file)));
            }
        }

        Assert.True(File.Exists(Path.Combine(crashed.Path, "openmodbus.db-journal")));

        AssertComplete(await new SqliteConfigurationStore(new(crashed.Path), Time).LoadAsync(Token));
    }

    [Fact(DisplayName = "VAR-62 when the copy cannot be made the configuration stays as it was, and the reason is given")]
    public async Task NeedsCopy()
    {
        Query(FirstVersion);
        Directory.CreateDirectory(CopyPath + ".tmp");

        var outcome = await Create().LoadAsync(Token);

        Assert.Equal(new LoadOutcome.Blocked(StorageFailure.CannotOpen), outcome);
        Assert.Equal(1L, Query("PRAGMA user_version"));
        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
    }

    [Fact(DisplayName = "VAR-62 when the upgrade fails the configuration stays as it was, and no copy is left")]
    public async Task ReportsFailedUpgrade()
    {
        Query(FirstVersion);

        // Something else took the name of the new table, so creating it fails after the copy.
        Query("CREATE TABLE variable (text TEXT)");

        var outcome = await Create().LoadAsync(Token);

        Assert.IsType<LoadOutcome.Blocked>(outcome);
        Assert.Equal(1L, Query("PRAGMA user_version"));
        Assert.Equal(2L, Query("SELECT count(*) FROM profile"));
        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
    }

    private static void AssertComplete(LoadOutcome outcome)
    {
        var loaded = Assert.IsType<LoadOutcome.Loaded>(outcome);
        Assert.Equal(Language.BrazilianPortuguese, loaded.Language);
        Assert.Equal(
            ["Bomba plc.local 502 1 1000 0", "Caldeira 10.0.0.5 1502 7 2500 0"],
            loaded.Profiles.Select(profile => $"{profile.Name.Value} {profile.Settings.Endpoint.Host.Value} {profile.Settings.Endpoint.Port.Value} {profile.Settings.Unit.Value} {profile.Settings.Timeout.Value} {profile.Variables.Count}").Order());
    }

    private static object? In(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void Run(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
