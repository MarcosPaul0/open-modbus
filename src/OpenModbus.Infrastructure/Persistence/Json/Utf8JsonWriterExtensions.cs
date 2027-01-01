using System.Text.Json;

namespace OpenModbus.Infrastructure.Persistence;

internal static class Utf8JsonWriterExtensions
{
    /// <summary>Writes a value that applies, and leaves out one that does not.</summary>
    public static void WriteOptional(this Utf8JsonWriter writer, string property, string? value)
    {
        if (value is not null)
        {
            writer.WriteString(property, value);
        }
    }

    public static void WriteOptional(this Utf8JsonWriter writer, string property, int? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(property, number);
        }
    }

    public static void WriteOptional(this Utf8JsonWriter writer, string property, bool? value)
    {
        if (value is { } flag)
        {
            writer.WriteBoolean(property, flag);
        }
    }
}
