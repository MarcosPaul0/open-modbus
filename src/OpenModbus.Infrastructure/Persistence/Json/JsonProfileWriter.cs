using System.Text.Json;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Writes profiles in the current version of the format.</summary>
internal static class JsonProfileWriter
{
    public static void Write(Utf8JsonWriter writer, IReadOnlyList<ConnectionProfile> profiles)
    {
        writer.WriteStartObject();
        writer.WriteString("format", JsonProfileFormat.Name);
        writer.WriteNumber("version", JsonProfileFormat.Version);
        writer.WriteStartArray("profiles");
        foreach (var profile in profiles)
        {
            var settings = StoredConnection.Of(profile.Settings);
            writer.WriteStartObject();
            writer.WriteString("name", profile.Name.Value);
            Write(writer, "type", settings.Type);
            Write(writer, "host", settings.Host);
            Write(writer, "port", settings.Port);
            Write(writer, "serialPort", settings.SerialPort);
            Write(writer, "baudRate", settings.BaudRate);
            Write(writer, "parity", settings.Parity);
            Write(writer, "stopBits", settings.StopBits);
            Write(writer, "unitId", settings.Unit);
            Write(writer, "timeoutMs", settings.TimeoutMs);
            writer.WriteNumber("intervalMs", profile.Reading.Interval.Value);
            writer.WriteBoolean("grouped", profile.Reading.Grouping.IsOn);
            writer.WriteNumber("largestGap", profile.Reading.Grouping.LargestGap);
            writer.WriteNumber("maxRegisters", profile.Reading.Grouping.MaxRegisters);
            writer.WriteNumber("maxBits", profile.Reading.Grouping.MaxBits);
            writer.WriteStartArray("variables");
            foreach (var variable in profile.Variables)
            {
                Write(writer, StoredVariable.Of(variable));
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>A value that does not apply to the interpretation is left out.</summary>
    private static void Write(Utf8JsonWriter writer, StoredVariable variable)
    {
        writer.WriteStartObject();
        Write(writer, "name", variable.Name);
        Write(writer, "description", variable.Description);
        Write(writer, "area", variable.Area);
        Write(writer, "address", variable.Address);
        Write(writer, "addressBase", variable.AddressBase);
        Write(writer, "interpretation", variable.Interpretation);
        Write(writer, "order", variable.Order);
        Write(writer, "bit", variable.Bit);
        Write(writer, "registers", variable.Registers);
        Write(writer, "swapsBytes", variable.SwapsBytes);
        Write(writer, "scale", variable.Scale);
        Write(writer, "offset", variable.Offset);
        Write(writer, "decimals", variable.Decimals);
        Write(writer, "unit", variable.Unit);
        Write(writer, "intervalMs", variable.IntervalMs);
        Write(writer, "observed", variable.IsObserved);
        writer.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter writer, string property, string? value)
    {
        if (value is not null)
        {
            writer.WriteString(property, value);
        }
    }

    private static void Write(Utf8JsonWriter writer, string property, int? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(property, number);
        }
    }

    private static void Write(Utf8JsonWriter writer, string property, bool? value)
    {
        if (value is { } flag)
        {
            writer.WriteBoolean(property, flag);
        }
    }
}
