using System.Globalization;
using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>
/// The configuration in a SQLite database. The library is synchronous inside, so every operation
/// leaves the thread of the caller.
/// </summary>
internal sealed class SqliteConfigurationStore(ConfigurationFolder folder, TimeProvider time) : IConfigurationStore
{
    public const string FileName = "openmodbus.db";
    public const int FormatVersion = 3;

    private const int FirstVersion = 1;
    private const int VariablesVersion = 2;

    private const string Tcp = "tcp";
    private const string Portuguese = "pt-BR";
    private const string English = "en-US";

    // What each version added, in order. A new database goes through all of them, so that it is equal to an upgraded one.
    // Each statement is alone: the library reports the error of the first one in a command, and may hide the ones after it.
    private static readonly string[][] _versions =
    [
        [
            // The first databases of this version also have preference.selected_profile, which nothing uses now.
            """
            CREATE TABLE profile (
              id TEXT PRIMARY KEY, name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE,
              type TEXT NOT NULL, host TEXT NOT NULL, port INTEGER NOT NULL,
              unit_id INTEGER NOT NULL, timeout_ms INTEGER NOT NULL) STRICT
            """,
            """
            CREATE TABLE preference (
              id INTEGER PRIMARY KEY CHECK (id = 1),
              language TEXT) STRICT
            """,
        ],
        [
            // A column that does not apply to the interpretation is null. The address is the one sent.
            """
            CREATE TABLE variable (
              id TEXT PRIMARY KEY,
              profile_id TEXT NOT NULL REFERENCES profile (id) ON DELETE CASCADE,
              name TEXT NOT NULL, name_key TEXT NOT NULL, description TEXT NOT NULL,
              area TEXT NOT NULL, address INTEGER NOT NULL, address_base INTEGER NOT NULL,
              interpretation TEXT NOT NULL,
              register_order TEXT, bit INTEGER, registers INTEGER, swaps_bytes INTEGER,
              scale TEXT, value_offset TEXT, decimals INTEGER, unit TEXT,
              is_observed INTEGER NOT NULL,
              UNIQUE (profile_id, name_key)) STRICT
            """,
        ],
        [
            "ALTER TABLE profile ADD COLUMN interval_ms INTEGER NOT NULL DEFAULT 1000",
            "ALTER TABLE profile ADD COLUMN is_grouped INTEGER NOT NULL DEFAULT 1",
            "ALTER TABLE profile ADD COLUMN largest_gap INTEGER NOT NULL DEFAULT 50",
            "ALTER TABLE profile ADD COLUMN max_registers INTEGER NOT NULL DEFAULT 125",
            "ALTER TABLE profile ADD COLUMN max_bits INTEGER NOT NULL DEFAULT 2000",

            // Null while the variable follows the interval of its profile.
            "ALTER TABLE variable ADD COLUMN interval_ms INTEGER",
        ],
    ];

    private const string ReadPlanColumns = "interval_ms, is_grouped, largest_gap, max_registers, max_bits";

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
        var version = Version(connection);
        switch (version)
        {
            case > FormatVersion:
                return new LoadOutcome.Blocked(StorageFailure.NewerVersion);
            case >= FirstVersion:
                break;
            case 0 when HasNoTable(connection):
                return new LoadOutcome.Empty();
            default:
                throw new FormatException($"Unknown format version: {version}");
        }

        using (var check = Command(connection, "PRAGMA quick_check(1)"))
        {
            if (check.ExecuteScalar() is not "ok")
            {
                throw new FormatException("The database failed its own check.");
            }
        }

        // Read before the upgrade, so that a damaged configuration is put aside and never upgraded.
        var loaded = Read(connection, version);
        return version < FormatVersion && Upgrade(connection, version) is { } failure ? new LoadOutcome.Blocked(failure) : loaded;
    }

    /// <summary>Adds what an older version did not have. A complete copy of it stays in the folder.</summary>
    /// <returns>Why nothing was changed, or null when everything was.</returns>
    private StorageFailure? Upgrade(SqliteConnection connection, long version)
    {
        var copy = FreeCopyPath($"openmodbus.version{version}", [""]);
        var unfinished = $"{copy}.tmp";
        try
        {
            using (var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = unfinished, Pooling = false }.ToString()))
            {
                target.Open();
                connection.BackupDatabase(target);
            }

            File.Move(unfinished, copy);
            using var transaction = connection.BeginTransaction(deferred: false);

            // Another window may have upgraded it while this one made the copy.
            if (Version(connection) == version)
            {
                ChangeFrom(connection, version);
            }

            transaction.Commit();
            return null;
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            Discard(unfinished);
            Discard(copy);
            return StorageFailures.Of(error);
        }
    }

    private static void ChangeFrom(SqliteConnection connection, long version)
    {
        foreach (var statement in _versions.Skip((int)version).SelectMany(statements => statements))
        {
            Execute(connection, statement);
        }

        Execute(connection, $"PRAGMA user_version = {FormatVersion}");
    }

    private static void Discard(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            // The first failure is the one to report, and a copy too many does no harm.
        }
    }

    /// <summary>
    /// Gives the damaged files another name, so that nothing writes to them again. The database goes last:
    /// a journal left behind would be applied to the next database.
    /// </summary>
    private LoadOutcome PutAside()
    {
        string[] suffixes = ["-journal", "-wal", ""];
        var copy = FreeCopyPath("openmodbus.damaged", suffixes);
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

    private string FreeCopyPath(string name, string[] suffixes)
    {
        var stamp = time.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var number = 1;
        string path;
        do
        {
            path = Path.Combine(folder.Path, $"{name}-{stamp}{(number == 1 ? "" : $"-{number}")}.db");
            number++;
        }
        while (suffixes.Any(suffix => File.Exists(path + suffix)));

        return path;
    }

    private static LoadOutcome.Loaded Read(SqliteConnection connection, long version)
    {
        var profiles = ReadProfiles(connection, version);
        if (profiles.Find(HasVariableTooLarge) is { } invalid)
        {
            throw new FormatException($"A stored variable is larger than the limit of its connection: {invalid.Name.Value}");
        }

        using var preferences = Command(connection, "SELECT language FROM preference");
        using var preference = preferences.ExecuteReader();
        return new(profiles, preference.Read() && !preference.IsDBNull(0) ? ReadLanguage(preference.GetString(0)) : null);
    }

    private static bool HasVariableTooLarge(ConnectionProfile profile) => profile.LargerThan(profile.Reading.Grouping) is not null;

    /// <param name="only">The profile to read, or null for all of them.</param>
    private static List<ConnectionProfile> ReadProfiles(SqliteConnection connection, long version, ProfileId? only = null)
    {
        var variables = version >= VariablesVersion ? ReadVariables(connection, version, only) : Enumerable.Empty<OwnedVariable>().ToLookup(owned => owned.Owner, owned => owned.Variable);
        List<ConnectionProfile> profiles = [];
        using var command = Command(connection, $"""
            SELECT id, name, type, host, port, unit_id, timeout_ms, {(version == FormatVersion ? ReadPlanColumns : "1000, 1, 50, 125, 2000")}
            FROM profile {(only is null ? "" : "WHERE id = $only")}
            """, ("$only", Text(only)));
        using var row = command.ExecuteReader();
        while (row.Read())
        {
            var id = new ProfileId(Guid.Parse(row.GetString(0)));
            profiles.Add(new(id, Valid(ProfileName.Create(row.GetString(1))), ReadSettings(row)) { Reading = ReadReading(row), Variables = [.. variables[id]] });
        }

        return profiles;
    }

    private static ILookup<ProfileId, Variable> ReadVariables(SqliteConnection connection, long version, ProfileId? only)
    {
        List<OwnedVariable> variables = [];
        using var command = Command(connection, $"""
            SELECT id, profile_id, name, description, area, address, address_base, interpretation,
              register_order, bit, registers, swaps_bytes, scale, value_offset, decimals, unit, is_observed, {(version == FormatVersion ? "interval_ms" : "NULL")}
            FROM variable {(only is null ? "" : "WHERE profile_id = $only")}
            """, ("$only", Text(only)));
        using var row = command.ExecuteReader();
        while (row.Read())
        {
            var stored = new StoredVariable(
                Name: row.GetString(2),
                Description: row.GetString(3),
                Area: row.GetString(4),
                Address: row.GetInt32(5),
                AddressBase: row.GetInt32(6),
                Interpretation: row.GetString(7),
                Order: Text(row, 8),
                Bit: Whole(row, 9),
                Registers: Whole(row, 10),
                SwapsBytes: Whole(row, 11) is { } swaps ? swaps != 0 : null,
                Scale: Text(row, 12),
                Offset: Text(row, 13),
                Decimals: Whole(row, 14),
                Unit: Text(row, 15),
                IntervalMs: Whole(row, 17),
                IsObserved: row.GetInt32(16) != 0);
            variables.Add(new(
                new(Guid.Parse(row.GetString(1))),
                stored.ToVariable(new(Guid.Parse(row.GetString(0)))) ?? throw new FormatException($"Invalid stored variable: {stored.Name}")));
        }

        return variables.ToLookup(owned => owned.Owner, owned => owned.Variable);
    }

    private static string? Text(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetString(column);

    private static int? Whole(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetInt32(column);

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

    private static ReadingOptions ReadReading(SqliteDataReader row) => new(
        Valid(ReadInterval.Create(row.GetInt32(7))),
        Valid(Grouping.Create(row.GetInt32(8) != 0, row.GetInt32(9), row.GetInt32(10), row.GetInt32(11))));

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
        catch (FormatException)
        {
            // What another program left in the same connection makes no sense.
            return StorageFailure.Damaged;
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
                ChangeFrom(connection, 0);
                break;
            default:
                return StorageFailure.Damaged;
        }

        if (change.Removed is not null)
        {
            Execute(connection, "DELETE FROM profile WHERE id = $id", ("$id", Text(change.Removed)));
        }

        if (change.RemovedVariable is { } removed)
        {
            Execute(connection, "DELETE FROM variable WHERE id = $id", ("$id", Text(removed)));
        }

        foreach (var profile in change.Put)
        {
            Put(connection, profile);
        }

        foreach (var (owner, variable) in change.PutVariables)
        {
            Put(connection, owner, variable);
        }

        if (change.Language is not null)
        {
            Execute(
                connection,
                "INSERT INTO preference (id, language) VALUES (1, $language) ON CONFLICT (id) DO UPDATE SET language = excluded.language",
                ("$language", Text(change.Language)));
        }

        // Another window may have stored a larger variable, or a smaller limit, that this one does not know. Leaving undoes everything.
        var touched = change.Put.Select(profile => profile.Id).Concat(change.PutVariables.Select(owned => owned.Owner)).Distinct();
        if (touched.Any(id => ReadProfiles(connection, FormatVersion, id).Exists(HasVariableTooLarge)))
        {
            return StorageFailure.Conflict;
        }

        transaction.Commit();
        _mayCreate = false;
        return null;
    }

    private static void Put(SqliteConnection connection, ConnectionProfile profile) => Execute(
        connection,
        """
        INSERT INTO profile (id, name, name_key, type, host, port, unit_id, timeout_ms, interval_ms, is_grouped, largest_gap, max_registers, max_bits)
        VALUES ($id, $name, $key, $type, $host, $port, $unit, $timeout, $interval, $grouped, $gap, $registers, $bits)
        ON CONFLICT (id) DO UPDATE SET
          name = excluded.name, name_key = excluded.name_key, type = excluded.type, host = excluded.host,
          port = excluded.port, unit_id = excluded.unit_id, timeout_ms = excluded.timeout_ms,
          interval_ms = excluded.interval_ms, is_grouped = excluded.is_grouped, largest_gap = excluded.largest_gap,
          max_registers = excluded.max_registers, max_bits = excluded.max_bits
        """,
        ("$id", Text(profile.Id)),
        ("$name", profile.Name.Value),
        ("$key", profile.Name.Key),
        ("$type", Tcp),
        ("$host", profile.Settings.Endpoint.Host.Value),
        ("$port", profile.Settings.Endpoint.Port.Value),
        ("$unit", profile.Settings.Unit.Value),
        ("$timeout", profile.Settings.Timeout.Value),
        ("$interval", profile.Reading.Interval.Value),
        ("$grouped", profile.Reading.Grouping.IsOn),
        ("$gap", profile.Reading.Grouping.LargestGap),
        ("$registers", profile.Reading.Grouping.MaxRegisters),
        ("$bits", profile.Reading.Grouping.MaxBits));

    private static void Put(SqliteConnection connection, ProfileId owner, Variable variable)
    {
        var stored = StoredVariable.Of(variable);
        Execute(
            connection,
            """
            INSERT INTO variable (id, profile_id, name, name_key, description, area, address, address_base, interpretation,
              register_order, bit, registers, swaps_bytes, scale, value_offset, decimals, unit, interval_ms, is_observed)
            VALUES ($id, $owner, $name, $key, $description, $area, $address, $base, $interpretation,
              $order, $bit, $registers, $swaps, $scale, $offset, $decimals, $unit, $interval, $observed)
            ON CONFLICT (id) DO UPDATE SET
              name = excluded.name, name_key = excluded.name_key, description = excluded.description, area = excluded.area,
              address = excluded.address, address_base = excluded.address_base, interpretation = excluded.interpretation,
              register_order = excluded.register_order, bit = excluded.bit, registers = excluded.registers,
              swaps_bytes = excluded.swaps_bytes, scale = excluded.scale, value_offset = excluded.value_offset,
              decimals = excluded.decimals, unit = excluded.unit, interval_ms = excluded.interval_ms, is_observed = excluded.is_observed
            """,
            ("$id", Text(variable.Id)),
            ("$owner", Text(owner)),
            ("$name", stored.Name),
            ("$key", variable.Name.Key),
            ("$description", stored.Description),
            ("$area", stored.Area),
            ("$address", stored.Address),
            ("$base", stored.AddressBase),
            ("$interpretation", stored.Interpretation),
            ("$order", stored.Order),
            ("$bit", stored.Bit),
            ("$registers", stored.Registers),
            ("$swaps", stored.SwapsBytes),
            ("$scale", stored.Scale),
            ("$offset", stored.Offset),
            ("$decimals", stored.Decimals),
            ("$unit", stored.Unit),
            ("$interval", stored.IntervalMs),
            ("$observed", stored.IsObserved));
    }

    private static string? Text(ProfileId? id) => id?.Value.ToString("D", CultureInfo.InvariantCulture);

    private static string Text(VariableId id) => id.Value.ToString("D", CultureInfo.InvariantCulture);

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
        using var command = Command(connection, sql, parameters);
        command.ExecuteNonQuery();
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, params ReadOnlySpan<(string Name, object? Value)> parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
