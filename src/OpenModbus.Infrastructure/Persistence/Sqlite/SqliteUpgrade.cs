using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Brings a database of an older version to the current one.</summary>
internal sealed class SqliteUpgrade(DatabaseCopies copies)
{
    /// <summary>Adds what an older version did not have. A complete copy of it stays in the folder.</summary>
    /// <returns>Why nothing was changed, or null when everything was.</returns>
    public StorageFailure? Run(SqliteConnection connection, long version)
    {
        var copy = copies.FreePath($"openmodbus.version{version}", [""]);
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
            if (SqliteSchema.Version(connection) == version)
            {
                SqliteSchema.ChangeFrom(connection, version);
            }

            transaction.Commit();
            return null;
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            DatabaseCopies.Discard(unfinished);
            DatabaseCopies.Discard(copy);
            return StorageFailures.Of(error);
        }
    }
}
