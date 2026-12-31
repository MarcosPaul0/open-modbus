using System.Globalization;
using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;
using OpenModbus.Infrastructure.Persistence;

namespace OpenModbus.Infrastructure.Tests.Persistence;

public sealed class StorageFailureTests : StoreTestBase
{
    private const string CopyName = "openmodbus.damaged-20261229-150405";

    [Fact(DisplayName = "PROF-22 what a crash leaves in the middle of a write opens as the complete previous configuration")]
    public async Task SurvivesCrash()
    {
        var profiles = Enumerable.Range(1, 300).Select(number => Profile($"Profile {number}", new string('a', 200))).ToList();
        await Open().WriteAsync(new() { Put = profiles }, Token);
        using var crashed = new TemporaryFolder();
        using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            connection.Open();
            Run(connection, "PRAGMA cache_size = 1");
            using var transaction = connection.BeginTransaction();
            Run(connection, "UPDATE tcp_server SET host = replace(host, 'a', 'b')");

            // The files as they are now are what a process that ends here leaves behind.
            foreach (var file in Directory.GetFiles(Folder.Path))
            {
                File.Copy(file, Path.Combine(crashed.Path, Path.GetFileName(file)));
            }
        }

        Assert.True(File.Exists(Path.Combine(crashed.Path, "openmodbus.db-journal")));
        Assert.Contains(new string('b', 200), await File.ReadAllTextAsync(Path.Combine(crashed.Path, "openmodbus.db"), Token));

        var store = new SqliteConfigurationStore(new ConfigurationFolder(crashed.Path), Time);
        var loaded = Assert.IsType<LoadOutcome.Loaded>(await store.LoadAsync(Token));

        Assert.Equal(profiles.ToHashSet(), loaded.Profiles.ToHashSet());
    }

    [Fact(DisplayName = "PROF-22 a change that fails halfway stores nothing of it, and PROF-23 gives the reason")]
    public async Task StoresAllOrNothing()
    {
        var pump = Profile("Pump");
        var boiler = Profile("Boiler");
        await Open().WriteAsync(new() { Put = [pump, boiler] }, Token);

        // Another window stored Boiler, and this one does not know.
        var failure = await Open().WriteAsync(new() { Removed = pump.Id, Put = [Profile("Mill"), Profile("BOILER")], Language = Language.English }, Token);

        Assert.Equal(StorageFailure.NameInUse, failure);
        var loaded = Assert.IsType<LoadOutcome.Loaded>(await Open().LoadAsync(Token));
        Assert.Equal(new[] { pump, boiler }.ToHashSet(), loaded.Profiles.ToHashSet());
        Assert.Null(loaded.Language);
    }

    [Fact(DisplayName = "PROF-23 a configuration locked by another program is not written, and the reason says so")]
    public async Task ReportsLock()
    {
        await Open().WriteAsync(new() { Put = [Profile("Pump")] }, Token);
        var store = Open();
        using var other = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        other.Open();
        Run(other, "BEGIN EXCLUSIVE");

        Assert.Equal(StorageFailure.InUse, await store.WriteAsync(new() { Put = [Profile("Mill")] }, Token));
    }

    [Fact(DisplayName = "PROF-23 a configuration that disappeared is not replaced by one with only the last change")]
    public async Task ReportsMissingFile()
    {
        await Open().WriteAsync(new() { Put = [Profile("Pump")] }, Token);
        var store = Open();
        File.Delete(DatabasePath);

        Assert.Equal(StorageFailure.CannotOpen, await store.WriteAsync(new() { Put = [Profile("Mill")] }, Token));
        Assert.False(File.Exists(DatabasePath));
    }

    [Theory(DisplayName = "PROF-23 each error of the disk has its reason")]
    [InlineData(3, StorageFailure.AccessDenied)]
    [InlineData(8, StorageFailure.AccessDenied)]
    [InlineData(6, StorageFailure.InUse)]
    [InlineData(11, StorageFailure.Damaged)]
    [InlineData(13, StorageFailure.DiskFull)]
    [InlineData(10, StorageFailure.Other)]
    public void MapsErrors(int code, StorageFailure failure) => Assert.Equal(failure, StorageFailures.Of(new SqliteException("", code)));

    [Fact(DisplayName = "PROF-23 a folder that cannot be created gives a reason")]
    public async Task ReportsFolder()
    {
        var file = Path.Combine(Folder.Path, "file");
        await File.WriteAllTextAsync(file, "", Token);
        var store = new SqliteConfigurationStore(new ConfigurationFolder(Path.Combine(file, "OpenModbus")), Time);
        await store.LoadAsync(Token);

        Assert.NotNull(await store.WriteAsync(new() { Put = [Profile("Mill")] }, Token));
    }

    [Theory(DisplayName = "PROF-26 a damaged configuration is kept under another name, and the application starts from nothing")]
    [InlineData("UPDATE tcp_server SET port = 0")]
    [InlineData("UPDATE tcp_server SET port = 9999999999")]
    [InlineData("UPDATE profile SET unit_id = 256")]
    [InlineData("UPDATE profile SET timeout_ms = 1")]
    [InlineData("UPDATE tcp_server SET host = ' '")]
    [InlineData("UPDATE profile SET name = ''")]
    [InlineData("UPDATE profile SET type = 'other'")]
    [InlineData("UPDATE profile SET id = 'x'")]
    [InlineData("INSERT INTO preference (id, language) VALUES (1, 'fr-FR') ON CONFLICT (id) DO UPDATE SET language = excluded.language")]
    [InlineData("DROP TABLE profile")]
    [InlineData("DROP TABLE variable")]
    [InlineData("DELETE FROM tcp_server")]
    [InlineData("DROP TABLE profile; CREATE TABLE profile (id TEXT, name TEXT, type TEXT, host TEXT, port INTEGER, unit_id INTEGER, timeout_ms INTEGER); INSERT INTO profile (port) VALUES (1)")]
    [InlineData("PRAGMA user_version = 0")]
    [InlineData("PRAGMA user_version = -1")]
    public async Task PutsInvalidValuesAside(string damage)
    {
        await Open().WriteAsync(new() { Put = [Profile("Pump")] }, Token);
        Query("PRAGMA foreign_keys = OFF;" + damage);
        var content = await File.ReadAllBytesAsync(DatabasePath, Token);

        await AssertPutAsideAsync(content);
    }

    [Fact(DisplayName = "PROF-26 a file that is not a database, and one with damaged pages, are kept under another name")]
    public async Task PutsBrokenFilesAside()
    {
        await File.WriteAllTextAsync(DatabasePath, new string('?', 5000), Token);
        await AssertPutAsideAsync(await File.ReadAllBytesAsync(DatabasePath, Token));

        File.Delete(Path.Combine(Folder.Path, CopyName + ".db"));
        File.Delete(DatabasePath);
        await Open().WriteAsync(new() { Put = [.. Enumerable.Range(1, 200).Select(number => Profile($"Profile {number}"))] }, Token);
        var content = await File.ReadAllBytesAsync(DatabasePath, Token);
        Array.Fill(content, (byte)0x5A, 4096, content.Length - 4096);
        await File.WriteAllBytesAsync(DatabasePath, content, Token);
        await AssertPutAsideAsync(content);
    }

    [Fact(DisplayName = "PROF-26 a second damaged configuration in the same second does not replace the first copy")]
    public async Task KeepsEveryCopy()
    {
        await File.WriteAllTextAsync(DatabasePath, "first damaged file", Token);
        await Create().LoadAsync(Token);
        await File.WriteAllTextAsync(DatabasePath, "second damaged file", Token);

        var outcome = Assert.IsType<LoadOutcome.Replaced>(await Create().LoadAsync(Token));

        Assert.Equal(Path.Combine(Folder.Path, CopyName + "-2.db"), outcome.CopyPath);
        Assert.Equal("first damaged file", await File.ReadAllTextAsync(Path.Combine(Folder.Path, CopyName + ".db"), Token));
        Assert.Equal("second damaged file", await File.ReadAllTextAsync(outcome.CopyPath, Token));
    }

    [Fact(DisplayName = "PROF-27 a configuration of a newer version is reported and stays byte for byte the same")]
    public async Task LeavesNewerVersion()
    {
        await Open().WriteAsync(new() { Put = [Profile("Pump")] }, Token);
        Query("DROP TABLE profile; PRAGMA user_version = 5");
        var content = await File.ReadAllBytesAsync(DatabasePath, Token);

        var outcome = await Create().LoadAsync(Token);

        Assert.Equal(new LoadOutcome.Blocked(StorageFailure.NewerVersion), outcome);
        Assert.Equal(content, await File.ReadAllBytesAsync(DatabasePath, Token));
        Assert.Equal([DatabasePath], Directory.GetFiles(Folder.Path));
    }

    [Fact(DisplayName = "PROF-27 a configuration that a newer version changed after this one opened is not written")]
    public async Task ChecksVersionOnWrite()
    {
        await Open().WriteAsync(new() { Put = [Profile("Pump")] }, Token);
        var store = Open();
        Query("PRAGMA user_version = 5");
        var content = await File.ReadAllBytesAsync(DatabasePath, Token);

        Assert.Equal(StorageFailure.NewerVersion, await store.WriteAsync(new() { Put = [Profile("Mill")] }, Token));

        Assert.Equal(content, await File.ReadAllBytesAsync(DatabasePath, Token));
    }

    [Fact(DisplayName = "PROF-28 something that cannot be opened is reported and left where it is")]
    public async Task ReportsUnopenable()
    {
        Directory.CreateDirectory(DatabasePath);

        Assert.Equal(new LoadOutcome.Blocked(StorageFailure.CannotOpen), await Create().LoadAsync(Token));

        Assert.True(Directory.Exists(DatabasePath));
    }

    [Fact(DisplayName = "PROF-28 a locked configuration is reported, not put aside")]
    public async Task ReportsLockedOnLoad()
    {
        await Open().WriteAsync(new() { Put = [Profile("Pump")] }, Token);
        using var other = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        other.Open();
        Run(other, "BEGIN EXCLUSIVE");

        Assert.Equal(new LoadOutcome.Blocked(StorageFailure.InUse), await Create().LoadAsync(Token));

        Assert.True(File.Exists(DatabasePath));
    }

    private async Task AssertPutAsideAsync(byte[] content)
    {
        var store = Create();

        var outcome = Assert.IsType<LoadOutcome.Replaced>(await store.LoadAsync(Token));

        Assert.Equal(Path.Combine(Folder.Path, CopyName + ".db"), outcome.CopyPath);
        Assert.Equal(content, await File.ReadAllBytesAsync(outcome.CopyPath, Token));

        // Saving works again and leaves the copy alone.
        var mill = Profile("Mill");
        Assert.Null(await store.WriteAsync(new() { Put = [mill] }, Token));
        Assert.Equal([mill], Assert.IsType<LoadOutcome.Loaded>(await Create().LoadAsync(Token)).Profiles);
        Assert.Equal(content, await File.ReadAllBytesAsync(outcome.CopyPath, Token));
    }

    private static void Run(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
