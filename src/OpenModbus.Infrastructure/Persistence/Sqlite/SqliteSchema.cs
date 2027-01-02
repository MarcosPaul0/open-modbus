using Microsoft.Data.Sqlite;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>The tables of the database, as each version of the format left them.</summary>
internal static class SqliteSchema
{
    public const int FormatVersion = 6;
    public const int FirstVersion = 1;
    public const int VariablesVersion = 2;
    public const int ReadPlanVersion = 3;
    public const int SerialVersion = 4;
    public const int AlertsVersion = 5;
    public const int BackgroundVersion = 6;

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
        [
            // A profile has one row in the table of its type.
            """
            CREATE TABLE tcp_server (
              profile_id TEXT PRIMARY KEY REFERENCES profile (id) ON DELETE CASCADE,
              host TEXT NOT NULL, port INTEGER NOT NULL) STRICT
            """,
            """
            CREATE TABLE serial_line (
              profile_id TEXT PRIMARY KEY REFERENCES profile (id) ON DELETE CASCADE,
              port TEXT NOT NULL, baud_rate INTEGER NOT NULL,
              parity TEXT NOT NULL, stop_bits INTEGER NOT NULL) STRICT
            """,
            "INSERT INTO tcp_server SELECT id, host, port FROM profile",
            "ALTER TABLE profile DROP COLUMN host",
            "ALTER TABLE profile DROP COLUMN port",
        ],
        [
            // Limits are text, so that no digit is lost. A moment is in UTC, as ISO 8601.
            """
            CREATE TABLE alert (
              id TEXT PRIMARY KEY,
              profile_id TEXT NOT NULL REFERENCES profile (id) ON DELETE CASCADE,
              name TEXT NOT NULL, name_key TEXT NOT NULL, joined_by TEXT NOT NULL,
              seconds_in_condition INTEGER NOT NULL, seconds_between INTEGER NOT NULL,
              is_enabled INTEGER NOT NULL, silenced_until TEXT,
              UNIQUE (profile_id, name_key)) STRICT
            """,
            """
            CREATE TABLE alert_group (
              alert_id TEXT NOT NULL REFERENCES alert (id) ON DELETE CASCADE,
              position INTEGER NOT NULL, joined_by TEXT NOT NULL,
              PRIMARY KEY (alert_id, position)) STRICT
            """,

            // The variable has no cascade, so that it never disappears from under an alert.
            """
            CREATE TABLE alert_condition (
              alert_id TEXT NOT NULL, group_position INTEGER NOT NULL, position INTEGER NOT NULL,
              variable_id TEXT NOT NULL REFERENCES variable (id),
              comparison TEXT NOT NULL, low TEXT, high TEXT, hysteresis TEXT,
              PRIMARY KEY (alert_id, group_position, position),
              FOREIGN KEY (alert_id, group_position) REFERENCES alert_group (alert_id, position) ON DELETE CASCADE) STRICT
            """,

            // A profile without a row has the initial alert.
            """
            CREATE TABLE communication_alert (
              profile_id TEXT PRIMARY KEY REFERENCES profile (id) ON DELETE CASCADE,
              news TEXT NOT NULL,
              seconds_in_condition INTEGER NOT NULL, seconds_between INTEGER NOT NULL,
              is_enabled INTEGER NOT NULL, silenced_until TEXT) STRICT
            """,
        ],
        [
            "ALTER TABLE preference ADD COLUMN open_profile TEXT REFERENCES profile (id) ON DELETE SET NULL",
            "ALTER TABLE preference ADD COLUMN told_background INTEGER NOT NULL DEFAULT 0",
        ],
    ];

    public static long Version(SqliteConnection connection) => connection.Number("PRAGMA user_version");

    public static bool HasNoTable(SqliteConnection connection) => connection.Number("SELECT count(*) FROM sqlite_schema") == 0;

    /// <summary>Brings the tables of a version, or of none, to the current one.</summary>
    public static void ChangeFrom(SqliteConnection connection, long version)
    {
        foreach (var statement in _versions.Skip((int)version).SelectMany(statements => statements))
        {
            connection.Execute(statement);
        }

        connection.Execute($"PRAGMA user_version = {FormatVersion}");
    }
}
