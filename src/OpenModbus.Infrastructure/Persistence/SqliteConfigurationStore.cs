using System.Globalization;
using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>
/// The configuration in a SQLite database. The library is synchronous inside, so every operation
/// leaves the thread of the caller.
/// </summary>
internal sealed class SqliteConfigurationStore(ConfigurationFolder folder, TimeProvider time) : IConfigurationStore
{
    public const string FileName = "openmodbus.db";
    public const int FormatVersion = 1;

    private const string Tcp = "tcp";
    private const string Portuguese = "pt-BR";
    private const string English = "en-US";

    private const string CreateTables = """
        CREATE TABLE profile (
          id TEXT PRIMARY KEY, name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE,
          type TEXT NOT NULL, host TEXT NOT NULL, port INTEGER NOT NULL,
          unit_id INTEGER NOT NULL, timeout_ms INTEGER NOT NULL) STRICT;
        CREATE TABLE preference (
          id INTEGER PRIMARY KEY CHECK (id = 1),
          selected_profile TEXT REFERENCES profile(id) ON DELETE SET NULL,
          language TEXT) STRICT;
        """;

    private readonly string _path = Path.Combine(folder.Path, FileName);

    // A database that disappears while the application runs is an error, not a reason to start an empty one.
    private bool _mayCreate;

    public Task<LoadOutcome> LoadAsync(CancellationToken cancellationToken) => Task.Run(Load, cancellationToken);

    public Task<StorageFailure?> WriteAsync(ConfigurationChange change, CancellationToken cancellationToken) =>
        Task.Run(() => Write(change), cancellationToken);

    private LoadOutcome Load()
    {
        try
        {
            // File.Exists would answer no for a file that the system hides from us.
            File.GetAttributes(_path);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            _mayCreate = true;
            return new LoadOutcome.Empty();
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            return new LoadOutcome.Blocked(StorageFailures.Of(error));
        }

        try
        {
            return LoadExisting();
        }
        catch (Exception error) when (StorageFailures.IsDamage(error))
        {
            return PutAside();
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            return new LoadOutcome.Blocked(StorageFailures.Of(error));
        }
    }

    private LoadOutcome LoadExisting()
    {
        using var connection = Open(SqliteOpenMode.ReadWrite);
        switch (Version(connection))
        {
            case > FormatVersion:
                return new LoadOutcome.Blocked(StorageFailure.NewerVersion);
            case FormatVersion:
                break;
            case 0 when HasNoTable(connection):
                return new LoadOutcome.Empty();
            case var version:
                throw new FormatException($"Unknown format version: {version}");
        }

        using (var check = Command(connection, "PRAGMA quick_check(1)"))
        {
            if (check.ExecuteScalar() is not "ok")
            {
                throw new FormatException("The database failed its own check.");
            }
        }

        return Read(connection);
    }

    /// <summary>
    /// Gives the damaged files another name, so that nothing writes to them again. The database goes last:
    /// a journal left behind would be applied to the next database.
    /// </summary>
    private LoadOutcome PutAside()
    {
        string[] suffixes = ["-journal", "-wal", ""];
        var copy = FreeCopyPath(suffixes);
        List<string> moved = [];
        try
        {
            foreach (var suffix in suffixes.Where(suffix => File.Exists(_path + suffix)))
            {
                File.Move(_path + suffix, copy + suffix);
                moved.Add(suffix);
            }

            _mayCreate = true;
            return new LoadOutcome.Replaced(copy);
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            foreach (var suffix in moved)
            {
                File.Move(copy + suffix, _path + suffix);
            }

            return new LoadOutcome.Blocked(StorageFailures.Of(error));
        }
    }

    private string FreeCopyPath(string[] suffixes)
    {
        var stamp = time.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var number = 1;
        string path;
        do
        {
            path = Path.Combine(folder.Path, $"openmodbus.damaged-{stamp}{(number == 1 ? "" : $"-{number}")}.db");
            number++;
        }
        while (suffixes.Any(suffix => File.Exists(path + suffix)));

        return path;
    }

    private static LoadOutcome.Loaded Read(SqliteConnection connection)
    {
        List<ConnectionProfile> profiles = [];
        using (var command = Command(connection, "SELECT id, name, type, host, port, unit_id, timeout_ms FROM profile"))
        using (var row = command.ExecuteReader())
        {
            while (row.Read())
            {
                profiles.Add(new(new(Guid.Parse(row.GetString(0))), Valid(ProfileName.Create(row.GetString(1))), ReadSettings(row)));
            }
        }

        using var preferences = Command(connection, "SELECT selected_profile, language FROM preference");
        using var preference = preferences.ExecuteReader();
        return preference.Read()
            ? new(
                profiles,
                preference.IsDBNull(0) ? null : new(Guid.Parse(preference.GetString(0))),
                preference.IsDBNull(1) ? null : ReadLanguage(preference.GetString(1)))
            : new(profiles, null, null);
    }

    private static Language ReadLanguage(string stored) => stored switch
    {
        Portuguese => Language.BrazilianPortuguese,
        English => Language.English,
        _ => throw new FormatException($"Unknown language: {stored}"),
    };

    private static string? Text(Language? language) => language switch
    {
        null => null,
        Language.BrazilianPortuguese => Portuguese,
        Language.English => English,
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };

    private static TcpSettings ReadSettings(SqliteDataReader row)
    {
        var type = row.GetString(2);
        return type == Tcp
            ? new(
                new(Valid(ServerHost.Create(row.GetString(3))), Valid(TcpPort.Create(row.GetInt32(4)))),
                Valid(UnitId.Create(row.GetInt32(5))),
                Valid(ResponseTimeout.Create(row.GetInt32(6))))
            : throw new FormatException($"Unknown connection type: {type}");
    }

    private static T Valid<T>(Result<T> result)
        where T : class => result.Value ?? throw new FormatException($"Invalid stored value: {result.Error}");

    private StorageFailure? Write(ConfigurationChange change)
    {
        try
        {
            return WriteAll(change);
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            return StorageFailures.Of(error);
        }
    }

    private StorageFailure? WriteAll(ConfigurationChange change)
    {
        if (_mayCreate)
        {
            Directory.CreateDirectory(folder.Path);
        }

        using var connection = Open(_mayCreate ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadWrite);
        using var transaction = connection.BeginTransaction(deferred: false);

        // Another window, maybe of a newer version, may have written since this one opened.
        switch (Version(connection))
        {
            case FormatVersion:
                break;
            case > FormatVersion:
                return StorageFailure.NewerVersion;
            case 0 when HasNoTable(connection):
                Execute(connection, CreateTables + $"PRAGMA user_version = {FormatVersion};");
                break;
            default:
                return StorageFailure.Damaged;
        }

        if (change.Removed is not null)
        {
            Execute(connection, "DELETE FROM profile WHERE id = $id", ("$id", Text(change.Removed)));
        }

        foreach (var profile in change.Put)
        {
            Put(connection, profile);
        }

        // Another window may have removed the profile meanwhile. The old selection then stays.
        Execute(
            connection,
            """
            INSERT INTO preference (id, selected_profile, language) VALUES (1, (SELECT id FROM profile WHERE id = $selected), $language)
            ON CONFLICT (id) DO UPDATE SET
              selected_profile = coalesce(excluded.selected_profile, selected_profile),
              language = coalesce(excluded.language, language)
            """,
            ("$selected", Text(change.Selected)),
            ("$language", Text(change.Language)));
        transaction.Commit();
        _mayCreate = false;
        return null;
    }

    private static void Put(SqliteConnection connection, ConnectionProfile profile) => Execute(
        connection,
        """
        INSERT INTO profile (id, name, name_key, type, host, port, unit_id, timeout_ms)
        VALUES ($id, $name, $key, $type, $host, $port, $unit, $timeout)
        ON CONFLICT (id) DO UPDATE SET
          name = excluded.name, name_key = excluded.name_key, type = excluded.type, host = excluded.host,
          port = excluded.port, unit_id = excluded.unit_id, timeout_ms = excluded.timeout_ms
        """,
        ("$id", Text(profile.Id)),
        ("$name", profile.Name.Value),
        ("$key", profile.Name.Key),
        ("$type", Tcp),
        ("$host", profile.Settings.Endpoint.Host.Value),
        ("$port", profile.Settings.Endpoint.Port.Value),
        ("$unit", profile.Settings.Unit.Value),
        ("$timeout", profile.Settings.Timeout.Value));

    private static string? Text(ProfileId? id) => id?.Value.ToString("D", CultureInfo.InvariantCulture);

    private static long Version(SqliteConnection connection) => Number(connection, "PRAGMA user_version");

    private static bool HasNoTable(SqliteConnection connection) => Number(connection, "SELECT count(*) FROM sqlite_schema") == 0;

    private SqliteConnection Open(SqliteOpenMode mode)
    {
        // Without a pool, no handle to the file outlives the operation.
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _path,
            Mode = mode,
            Pooling = false,
            ForeignKeys = true,
            DefaultTimeout = 2,
        }.ToString());
        try
        {
            connection.Open();
            Execute(connection, "PRAGMA synchronous = FULL");
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static long Number(SqliteConnection connection, string sql)
    {
        using var command = Command(connection, sql);
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static void Execute(SqliteConnection connection, string sql, params ReadOnlySpan<(string Name, object? Value)> parameters)
    {
        using var command = Command(connection, sql);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        command.ExecuteNonQuery();
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        return command;
    }
}
