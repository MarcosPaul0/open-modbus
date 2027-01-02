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
            writer.WriteOptional("type", settings.Type);
            writer.WriteOptional("host", settings.Host);
            writer.WriteOptional("port", settings.Port);
            writer.WriteOptional("serialPort", settings.SerialPort);
            writer.WriteOptional("baudRate", settings.BaudRate);
            writer.WriteOptional("parity", settings.Parity);
            writer.WriteOptional("stopBits", settings.StopBits);
            writer.WriteOptional("unitId", settings.Unit);
            writer.WriteOptional("timeoutMs", settings.TimeoutMs);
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
            JsonAlertWriter.Write(writer, profile);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>A value that does not apply to the interpretation is left out.</summary>
    private static void Write(Utf8JsonWriter writer, StoredVariable variable)
    {
        writer.WriteStartObject();
        writer.WriteOptional("name", variable.Name);
        writer.WriteOptional("description", variable.Description);
        writer.WriteOptional("area", variable.Area);
        writer.WriteOptional("address", variable.Address);
        writer.WriteOptional("addressBase", variable.AddressBase);
        writer.WriteOptional("interpretation", variable.Interpretation);
        writer.WriteOptional("order", variable.Order);
        writer.WriteOptional("bit", variable.Bit);
        writer.WriteOptional("registers", variable.Registers);
        writer.WriteOptional("swapsBytes", variable.SwapsBytes);
        writer.WriteOptional("scale", variable.Scale);
        writer.WriteOptional("offset", variable.Offset);
        writer.WriteOptional("decimals", variable.Decimals);
        writer.WriteOptional("unit", variable.Unit);
        writer.WriteOptional("intervalMs", variable.IntervalMs);
        writer.WriteOptional("observed", variable.IsObserved);
        writer.WriteEndObject();
    }
}
