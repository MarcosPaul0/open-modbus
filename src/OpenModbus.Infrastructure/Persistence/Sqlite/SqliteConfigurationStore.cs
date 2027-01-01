using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>
/// The configuration in a SQLite database. The library is synchronous inside, so every operation
/// leaves the thread of the caller.
/// </summary>
internal sealed class SqliteConfigurationStore(ConfigurationFolder folder, TimeProvider time) : IConfigurationStore
{
    public const string FileName = "openmodbus.db";
    public const int FormatVersion = SqliteSchema.FormatVersion;

    private readonly string _path = Path.Combine(folder.Path, FileName);
    private readonly DatabaseCopies _copies = new(folder, time);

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
        var version = SqliteSchema.Version(connection);
        switch (version)
        {
            case > FormatVersion:
                return new LoadOutcome.Blocked(StorageFailure.NewerVersion);
            case >= SqliteSchema.FirstVersion:
                break;
            case 0 when SqliteSchema.HasNoTable(connection):
                return new LoadOutcome.Empty();
            default:
                throw new FormatException($"Unknown format version: {version}");
        }

        using (var check = connection.Command("PRAGMA quick_check(1)"))
        {
            if (check.ExecuteScalar() is not "ok")
            {
                throw new FormatException("The database failed its own check.");
            }
        }

        // Read before the upgrade, so that a damaged configuration is put aside and never upgraded.
        var loaded = SqliteReader.Read(connection, version);
        return version < FormatVersion && new SqliteUpgrade(_copies).Run(connection, version) is { } failure ? new LoadOutcome.Blocked(failure) : loaded;
    }

    /// <summary>
    /// Gives the damaged files another name, so that nothing writes to them again. The database goes last:
    /// a journal left behind would be applied to the next database.
    /// </summary>
    private LoadOutcome PutAside()
    {
        string[] suffixes = ["-journal", "-wal", ""];
        var copy = _copies.FreePath("openmodbus.damaged", suffixes);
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
        switch (SqliteSchema.Version(connection))
        {
            case FormatVersion:
                break;
            case > FormatVersion:
                return StorageFailure.NewerVersion;
            case 0 when SqliteSchema.HasNoTable(connection):
                SqliteSchema.ChangeFrom(connection, 0);
                break;
            default:
                return StorageFailure.Damaged;
        }

        SqliteWriter.Write(connection, change);

        // Another window may have stored a larger variable, a smaller limit or an alert that this one does not know. Leaving undoes everything.
        var touched = change.Put.Select(profile => profile.Id).Concat(change.PutVariables.Select(owned => owned.Owner)).Concat(change.PutAlerts.Select(owned => owned.Owner)).Distinct();
        if (touched.Any(id => SqliteReader.ReadProfiles(connection, FormatVersion, id).Exists(profile => SqliteReader.HasVariableTooLarge(profile) || SqliteReader.HasUnsuitedAlert(profile))))
        {
            return StorageFailure.Conflict;
        }

        transaction.Commit();
        _mayCreate = false;
        return null;
    }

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
            connection.Execute("PRAGMA synchronous = FULL");
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
