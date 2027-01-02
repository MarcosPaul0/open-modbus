using Microsoft.Data.Sqlite;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Writes a change in the rows of the current version, inside the transaction of the caller.</summary>
internal static class SqliteWriter
{
    public static void Write(SqliteConnection connection, ConfigurationChange change)
    {
        if (change.Removed is not null)
        {
            connection.Execute("DELETE FROM profile WHERE id = $id", ("$id", StoredTexts.Of(change.Removed)));
        }

        // Before the variable, which cannot go while a condition uses it.
        foreach (var alert in change.RemovedAlerts)
        {
            connection.Execute("DELETE FROM alert WHERE id = $id", ("$id", StoredTexts.Of(alert)));
        }

        if (change.RemovedVariable is { } removed)
        {
            connection.Execute("DELETE FROM variable WHERE id = $id", ("$id", StoredTexts.Of(removed)));
        }

        foreach (var profile in change.Put)
        {
            Put(connection, profile);
        }

        foreach (var (owner, variable) in change.PutVariables)
        {
            Put(connection, owner, variable);
        }

        foreach (var (owner, alert) in change.PutAlerts)
        {
            Put(connection, owner, alert);
        }

        foreach (var (owner, alert) in change.PutCommunication)
        {
            Put(connection, owner, alert);
        }

        if (change.Language is not null)
        {
            connection.Execute(
                "INSERT INTO preference (id, language) VALUES (1, $language) ON CONFLICT (id) DO UPDATE SET language = excluded.language",
                ("$language", StoredTexts.Of(change.Language)));
        }

        if (change.LastOpen is { } last)
        {
            connection.Execute(
                "INSERT INTO preference (id, open_profile) VALUES (1, $open) ON CONFLICT (id) DO UPDATE SET open_profile = excluded.open_profile",
                ("$open", StoredTexts.Of(last.Id)));
        }

        if (change.ToldBackground)
        {
            connection.Execute("INSERT INTO preference (id, told_background) VALUES (1, 1) ON CONFLICT (id) DO UPDATE SET told_background = 1");
        }
    }

    private static void Put(SqliteConnection connection, ConnectionProfile profile)
    {
        var settings = StoredConnection.Of(profile.Settings);
        connection.Execute(
            """
            INSERT INTO profile (id, name, name_key, type, unit_id, timeout_ms, interval_ms, is_grouped, largest_gap, max_registers, max_bits)
            VALUES ($id, $name, $key, $type, $unit, $timeout, $interval, $grouped, $gap, $registers, $bits)
            ON CONFLICT (id) DO UPDATE SET
              name = excluded.name, name_key = excluded.name_key, type = excluded.type,
              unit_id = excluded.unit_id, timeout_ms = excluded.timeout_ms,
              interval_ms = excluded.interval_ms, is_grouped = excluded.is_grouped, largest_gap = excluded.largest_gap,
              max_registers = excluded.max_registers, max_bits = excluded.max_bits
            """,
            ("$id", StoredTexts.Of(profile.Id)),
            ("$name", profile.Name.Value),
            ("$key", profile.Name.Key),
            ("$type", settings.Type),
            ("$unit", settings.Unit),
            ("$timeout", settings.TimeoutMs),
            ("$interval", profile.Reading.Interval.Value),
            ("$grouped", profile.Reading.Grouping.IsOn),
            ("$gap", profile.Reading.Grouping.LargestGap),
            ("$registers", profile.Reading.Grouping.MaxRegisters),
            ("$bits", profile.Reading.Grouping.MaxBits));
        PutTarget(connection, profile.Id, settings);
    }

    /// <summary>Stores where the device is, in the table of the type. What another type had is of no use any more.</summary>
    private static void PutTarget(SqliteConnection connection, ProfileId profile, StoredConnection settings)
    {
        var id = StoredTexts.Of(profile);
        connection.Execute("DELETE FROM tcp_server WHERE profile_id = $id", ("$id", id));
        connection.Execute("DELETE FROM serial_line WHERE profile_id = $id", ("$id", id));
        if (settings.Type == StoredConnection.Tcp)
        {
            connection.Execute("INSERT INTO tcp_server (profile_id, host, port) VALUES ($id, $host, $port)", ("$id", id), ("$host", settings.Host), ("$port", settings.Port));
        }
        else
        {
            connection.Execute(
                "INSERT INTO serial_line (profile_id, port, baud_rate, parity, stop_bits) VALUES ($id, $port, $speed, $parity, $stop)",
                ("$id", id),
                ("$port", settings.SerialPort),
                ("$speed", settings.BaudRate),
                ("$parity", settings.Parity),
                ("$stop", settings.StopBits));
        }
    }

    /// <summary>Stores an alert, whose groups take the place of the ones that it had.</summary>
    private static void Put(SqliteConnection connection, ProfileId owner, AlertRule alert)
    {
        var (id, stored) = (StoredTexts.Of(alert.Id), StoredAlert.Of(alert, StoredTexts.Of));
        connection.Execute(
            """
            INSERT INTO alert (id, profile_id, name, name_key, joined_by, seconds_in_condition, seconds_between, is_enabled, silenced_until)
            VALUES ($id, $owner, $name, $key, $joined, $lasting, $between, $enabled, $silenced)
            ON CONFLICT (id) DO UPDATE SET
              name = excluded.name, name_key = excluded.name_key, joined_by = excluded.joined_by,
              seconds_in_condition = excluded.seconds_in_condition, seconds_between = excluded.seconds_between, is_enabled = excluded.is_enabled,
              silenced_until = excluded.silenced_until
            """,
            ("$id", id),
            ("$owner", StoredTexts.Of(owner)),
            ("$name", stored.Name),
            ("$key", alert.Name.Key),
            ("$joined", stored.JoinedBy),
            ("$lasting", stored.SecondsInCondition),
            ("$between", stored.SecondsBetween),
            ("$enabled", stored.IsEnabled),
            ("$silenced", StoredTexts.Of(alert.SilencedUntil)));
        connection.Execute("DELETE FROM alert_group WHERE alert_id = $id", ("$id", id));
        foreach (var (group, (joinedBy, conditions)) in stored.Groups.Index())
        {
            connection.Execute("INSERT INTO alert_group (alert_id, position, joined_by) VALUES ($id, $group, $joined)", ("$id", id), ("$group", group), ("$joined", joinedBy));
            foreach (var (position, condition) in conditions.Index())
            {
                connection.Execute(
                    "INSERT INTO alert_condition (alert_id, group_position, position, variable_id, comparison, low, high, hysteresis) VALUES ($id, $group, $position, $variable, $comparison, $low, $high, $hysteresis)",
                    ("$id", id),
                    ("$group", group),
                    ("$position", position),
                    ("$variable", condition.Variable),
                    ("$comparison", condition.Comparison),
                    ("$low", condition.Low),
                    ("$high", condition.High),
                    ("$hysteresis", condition.Hysteresis));
            }
        }
    }

    private static void Put(SqliteConnection connection, ProfileId owner, CommunicationAlert alert)
    {
        var stored = StoredCommunicationAlert.Of(alert);
        connection.Execute(
            """
            INSERT INTO communication_alert (profile_id, news, seconds_in_condition, seconds_between, is_enabled, silenced_until)
            VALUES ($owner, $news, $lasting, $between, $enabled, $silenced)
            ON CONFLICT (profile_id) DO UPDATE SET
              news = excluded.news, seconds_in_condition = excluded.seconds_in_condition, seconds_between = excluded.seconds_between,
              is_enabled = excluded.is_enabled, silenced_until = excluded.silenced_until
            """,
            ("$owner", StoredTexts.Of(owner)),
            ("$news", stored.News),
            ("$lasting", stored.SecondsInCondition),
            ("$between", stored.SecondsBetween),
            ("$enabled", stored.IsEnabled),
            ("$silenced", StoredTexts.Of(alert.SilencedUntil)));
    }

    private static void Put(SqliteConnection connection, ProfileId owner, Variable variable)
    {
        var stored = StoredVariable.Of(variable);
        connection.Execute(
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
            ("$id", StoredTexts.Of(variable.Id)),
            ("$owner", StoredTexts.Of(owner)),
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
}
