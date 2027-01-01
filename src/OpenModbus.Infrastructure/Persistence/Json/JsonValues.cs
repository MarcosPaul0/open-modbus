using System.Text.Json;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Takes values from a file that anyone may have changed. What is missing or of another kind is null.</summary>
internal static class JsonValues
{
    public static bool IsPresent(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out _);

    public static bool? Flag(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;

    public static string? Text(JsonElement element, string property)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            // JSON can carry half of a surrogate pair, which is no text.
            return null;
        }
    }

    public static int? Number(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
            ? number
            : null;

    /// <summary>Every item of a list, or null when there is no list or one of the items is invalid.</summary>
    public static List<T>? ReadList<T>(JsonElement element, string property, Func<JsonElement, T?> read)
        where T : class
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(property, out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        List<T> items = [];
        foreach (var item in list.EnumerateArray())
        {
            if (read(item) is not { } valid)
            {
                return null;
            }

            items.Add(valid);
        }

        return items;
    }
}
