using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Rebuilds the configuration from the rows of any version. What makes no sense is a <see cref="FormatException"/>.</summary>
internal static class SqliteReader
{
    private const string ReadPlanColumns = "interval_ms, is_grouped, largest_gap, max_registers, max_bits";
    private const string ConnectionColumns = "tcp_server.host, tcp_server.port, serial_line.port, baud_rate, parity, stop_bits";
    private const string ConnectionTables = "LEFT JOIN tcp_server ON tcp_server.profile_id = profile.id LEFT JOIN serial_line ON serial_line.profile_id = profile.id";

    public static LoadOutcome.Loaded Read(SqliteConnection connection, long version)
    {
        var profiles = ReadProfiles(connection, version);
        if (profiles.Find(HasVariableTooLarge) is { } invalid)
        {
            throw new FormatException($"A stored variable is larger than the limit of its connection: {invalid.Name.Value}");
        }

        if (profiles.Find(HasUnsuitedAlert) is { } unsuited)
        {
            throw new FormatException($"A stored alert does not suit the variables of its connection: {unsuited.Name.Value}");
        }

        using var preferences = connection.Command($"SELECT language, {(version >= SqliteSchema.BackgroundVersion ? "open_profile, told_background" : "NULL, 0")} FROM preference");
        using var preference = preferences.ExecuteReader();
        return preference.Read()
            ? new(profiles, preference.IsDBNull(0) ? null : StoredTexts.LanguageOf(preference.GetString(0)))
            {
                LastOpen = preference.IsDBNull(1) ? null : new ProfileId(Guid.Parse(preference.GetString(1))),
                HasToldBackground = preference.GetBoolean(2),
            }
            : new(profiles, null);
    }

    /// <summary>Whether a variable does not fit in the largest request of its own connection.</summary>
    public static bool HasVariableTooLarge(ConnectionProfile profile) => profile.LargerThan(profile.Reading.Grouping) is not null;

    /// <summary>Whether an alert compares a variable that its connection does not have, or one with another kind of value.</summary>
    public static bool HasUnsuitedAlert(ConnectionProfile profile) => profile.Alerts.Any(alert => !alert.Suits(profile.Variables));

    /// <param name="only">The profile to read, or null for all of them.</param>
    public static List<ConnectionProfile> ReadProfiles(SqliteConnection connection, long version, ProfileId? only = null)
    {
        var variables = version >= SqliteSchema.VariablesVersion ? ReadVariables(connection, version, only) : Enumerable.Empty<OwnedVariable>().ToLookup(owned => owned.Owner, owned => owned.Variable);
        var alerts = version >= SqliteSchema.AlertsVersion ? ReadAlerts(connection, only) : Enumerable.Empty<OwnedAlert>().ToLookup(owned => owned.Owner, owned => owned.Alert);
        var communication = version >= SqliteSchema.AlertsVersion ? ReadCommunication(connection) : [];
        List<ConnectionProfile> profiles = [];
        using var command = connection.Command($"""
            SELECT id, name, type, unit_id, timeout_ms, {(version >= SqliteSchema.ReadPlanVersion ? ReadPlanColumns : "1000, 1, 50, 125, 2000")},
              {(version >= SqliteSchema.SerialVersion ? ConnectionColumns : "host, port, NULL, NULL, NULL, NULL")}
            FROM profile {(version >= SqliteSchema.SerialVersion ? ConnectionTables : "")} {(only is null ? "" : "WHERE id = $only")}
            """, ("$only", StoredTexts.Of(only)));
        using var row = command.ExecuteReader();
        while (row.Read())
        {
            var id = new ProfileId(Guid.Parse(row.GetString(0)));
            profiles.Add(new(id, Valid(ProfileName.Create(row.GetString(1))), ReadSettings(row))
            {
                Reading = ReadReading(row),
                Variables = [.. variables[id]],
                Alerts = [.. alerts[id]],
                Communication = communication.GetValueOrDefault(id, CommunicationAlert.Default),
            });
        }

        return profiles;
    }

    private static ILookup<ProfileId, Variable> ReadVariables(SqliteConnection connection, long version, ProfileId? only)
    {
        List<OwnedVariable> variables = [];
        using var command = connection.Command($"""
            SELECT id, profile_id, name, description, area, address, address_base, interpretation,
              register_order, bit, registers, swaps_bytes, scale, value_offset, decimals, unit, is_observed, {(version >= SqliteSchema.ReadPlanVersion ? "interval_ms" : "NULL")}
            FROM variable {(only is null ? "" : "WHERE profile_id = $only")}
            """, ("$only", StoredTexts.Of(only)));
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

    private static ILookup<ProfileId, AlertRule> ReadAlerts(SqliteConnection connection, ProfileId? only)
    {
        var groups = ReadGroups(connection);
        List<OwnedAlert> alerts = [];
        using var command = connection.Command($"""
            SELECT id, profile_id, name, joined_by, seconds_in_condition, seconds_between, is_enabled, silenced_until
            FROM alert {(only is null ? "" : "WHERE profile_id = $only")}
            """, ("$only", StoredTexts.Of(only)));
        using var row = command.ExecuteReader();
        while (row.Read())
        {
            var stored = new StoredAlert(row.GetString(2), row.GetString(3), row.GetInt32(4), row.GetInt32(5), row.GetInt32(6) != 0, [.. groups[row.GetString(0)]]);
            var alert = stored.ToAlert(new(Guid.Parse(row.GetString(0))), id => new(Guid.Parse(id!))) ?? throw new FormatException($"Invalid stored alert: {stored.Name}");
            alerts.Add(new(new(Guid.Parse(row.GetString(1))), alert.WithSilence(StoredTexts.MomentOf(Text(row, 7)))));
        }

        return alerts.ToLookup(owned => owned.Owner, owned => owned.Alert);
    }

    /// <summary>The communication alerts that the user changed.</summary>
    private static Dictionary<ProfileId, CommunicationAlert> ReadCommunication(SqliteConnection connection)
    {
        Dictionary<ProfileId, CommunicationAlert> alerts = [];
        using var command = connection.Command("SELECT profile_id, news, seconds_in_condition, seconds_between, is_enabled, silenced_until FROM communication_alert");
        using var row = command.ExecuteReader();
        while (row.Read())
        {
            var stored = new StoredCommunicationAlert(row.GetString(1), row.GetInt32(2), row.GetInt32(3), row.GetInt32(4) != 0);
            var alert = stored.ToAlert() ?? throw new FormatException("Invalid stored communication alert");
            alerts.Add(new(Guid.Parse(row.GetString(0))), alert with { SilencedUntil = StoredTexts.MomentOf(Text(row, 5)) });
        }

        return alerts;
    }

    /// <summary>The groups of every alert, by its ID as it is stored.</summary>
    private static ILookup<string, StoredGroup> ReadGroups(SqliteConnection connection)
    {
        Dictionary<(string Alert, int Position), List<StoredCondition>> conditions = [];
        using (var command = connection.Command("SELECT alert_id, group_position, variable_id, comparison, low, high, hysteresis FROM alert_condition ORDER BY alert_id, group_position, position"))
        using (var row = command.ExecuteReader())
        {
            while (row.Read())
            {
                var group = (row.GetString(0), row.GetInt32(1));
                conditions.TryAdd(group, []);
                conditions[group].Add(new(row.GetString(2), row.GetString(3), Text(row, 4), Text(row, 5), Text(row, 6)));
            }
        }

        List<(string Alert, StoredGroup Group)> groups = [];
        using (var command = connection.Command("SELECT alert_id, position, joined_by FROM alert_group ORDER BY alert_id, position"))
        using (var row = command.ExecuteReader())
        {
            while (row.Read())
            {
                groups.Add((row.GetString(0), new(row.GetString(2), conditions.GetValueOrDefault((row.GetString(0), row.GetInt32(1)), []))));
            }
        }

        return groups.ToLookup(owned => owned.Alert, owned => owned.Group);
    }

    private static string? Text(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetString(column);

    private static int? Whole(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetInt32(column);

    private static ConnectionSettings ReadSettings(SqliteDataReader row)
    {
        var stored = new StoredConnection(row.GetString(2), row.GetInt32(3), row.GetInt32(4))
        {
            Host = Text(row, 10),
            Port = Whole(row, 11),
            SerialPort = Text(row, 12),
            BaudRate = Whole(row, 13),
            Parity = Text(row, 14),
            StopBits = Whole(row, 15),
        };
        return stored.ToSettings() ?? throw new FormatException($"Invalid stored connection of type {stored.Type}");
    }

    private static ReadingOptions ReadReading(SqliteDataReader row) => new(
        Valid(ReadInterval.Create(row.GetInt32(5))),
        Valid(Grouping.Create(row.GetInt32(6) != 0, row.GetInt32(7), row.GetInt32(8), row.GetInt32(9))));

    private static T Valid<T>(Result<T> result)
        where T : class => result.Value ?? throw new FormatException($"Invalid stored value: {result.Error}");
}
