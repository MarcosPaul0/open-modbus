using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Turns the errors of the disk and of SQLite into reasons that the user can act on.</summary>
internal static class StorageFailures
{
    // https://sqlite.org/rescode.html
    private const int LogicError = 1;
    private const int PermissionDenied = 3;
    private const int Busy = 5;
    private const int Locked = 6;
    private const int ReadOnly = 8;
    private const int Corrupt = 11;
    private const int Full = 13;
    private const int CannotOpen = 14;
    private const int NotADatabase = 26;
    private const int UniqueConstraint = 2067;
    private const int ForeignKeyConstraint = 787;

    // Win32 gives these in the low half of the result code, and .NET gives the first one on every system.
    private const int WindowsDiskFull = unchecked((int)0x80070070);

    public static bool IsExpected(Exception error) => error is SqliteException or IOException or UnauthorizedAccessException;

    public static StorageFailure Of(Exception error) => error switch
    {
        SqliteException { SqliteExtendedErrorCode: UniqueConstraint } => StorageFailure.NameInUse,

        // Another window removed what the change is about, or used what it removes.
        SqliteException { SqliteExtendedErrorCode: ForeignKeyConstraint } => StorageFailure.Conflict,
        SqliteException sqlite => sqlite.SqliteErrorCode switch
        {
            PermissionDenied or ReadOnly => StorageFailure.AccessDenied,
            Busy or Locked => StorageFailure.InUse,
            Corrupt or NotADatabase => StorageFailure.Damaged,
            Full => StorageFailure.DiskFull,
            CannotOpen => StorageFailure.CannotOpen,
            _ => StorageFailure.Other,
        },
        UnauthorizedAccessException => StorageFailure.AccessDenied,
        IOException { HResult: WindowsDiskFull } => StorageFailure.DiskFull,
        IOException => StorageFailure.CannotOpen,
        _ => StorageFailure.Other,
    };

    /// <summary>Whether what is stored makes no sense, and not only cannot be reached now.</summary>
    public static bool IsDamage(Exception error) => error is FormatException or InvalidCastException or OverflowException

        // A value is missing from a table that someone else created.
        or InvalidOperationException

        // A table or a column that should exist is missing.
        or SqliteException { SqliteErrorCode: LogicError or Corrupt or NotADatabase };
}
