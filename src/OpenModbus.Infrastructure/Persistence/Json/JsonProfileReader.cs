using System.Text.Json;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>Reads the profiles of any version of the format, all of them or none.</summary>
internal static class JsonProfileReader
{
    public static ProfileFileOutcome Read(JsonElement root)
    {
        if (Text(root, "format") != JsonProfileFormat.Name || Number(root, "version") is not (>= JsonProfileFormat.FirstVersion and var version))
        {
            return new ProfileFileOutcome.NotAProfileFile();
        }

        if (version > JsonProfileFormat.Version)
        {
            return new ProfileFileOutcome.NewerVersion();
        }

        if (!root.TryGetProperty("profiles", out var profiles) || profiles.ValueKind != JsonValueKind.Array)
        {
            return new ProfileFileOutcome.NotAProfileFile();
        }

        List<ImportedProfile> imported = [];
        foreach (var (index, element) in profiles.EnumerateArray().Index())
        {
            if (ReadProfile(element, version) is not { } profile)
            {
                return new ProfileFileOutcome.InvalidProfile(index + 1, ProfileName.Create(Text(element, "name")).Value?.Value);
            }

            imported.Add(profile);
        }

        return imported.Count == 0 ? new ProfileFileOutcome.NoProfile() : new ProfileFileOutcome.Read(imported);
    }

    private static ImportedProfile? ReadProfile(JsonElement element, int version) =>
        ProfileName.Create(Text(element, "name")).Value is { } name
        && ReadSettings(element, version) is { } settings
        && (version > JsonProfileFormat.SecondVersion ? ReadReading(element) : ReadingOptions.Default) is { } reading
        && (version > JsonProfileFormat.FirstVersion ? ReadVariables(element, version) : []) is { } variables
        && variables.All(variable => reading.Grouping.Allows(variable.Range))
            ? new(name, settings, reading, variables)
            : null;

    private static ConnectionSettings? ReadSettings(JsonElement profile, int version)
    {
        var stored = new StoredConnection(Text(profile, "type"), Number(profile, "unitId"), Number(profile, "timeoutMs"))
        {
            Host = Text(profile, "host"),
            Port = Number(profile, "port"),
            SerialPort = Text(profile, "serialPort"),
            BaudRate = Number(profile, "baudRate"),
            Parity = Text(profile, "parity"),
            StopBits = Number(profile, "stopBits"),
        };
        return version > JsonProfileFormat.ThirdVersion || stored.Type == StoredConnection.Tcp ? stored.ToSettings() : null;
    }

    private static ReadingOptions? ReadReading(JsonElement profile) =>
        Valid(profile, "intervalMs", ReadInterval.Create) is { } interval
        && Flag(profile, "grouped") is { } isOn
        && Number(profile, "largestGap") is { } gap
        && Number(profile, "maxRegisters") is { } registers
        && Number(profile, "maxBits") is { } bits
        && Grouping.Create(isOn, gap, registers, bits).Value is { } grouping
            ? new(interval, grouping)
            : null;

    /// <summary>The variables of a profile, or null when one of them is invalid or two have the same name.</summary>
    private static IReadOnlyList<Variable>? ReadVariables(JsonElement profile, int version)
    {
        if (!profile.TryGetProperty("variables", out var elements))
        {
            return [];
        }

        if (elements.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        List<Variable> variables = [];
        HashSet<string> taken = [];
        foreach (var element in elements.EnumerateArray())
        {
            if (ReadVariable(element, version) is not { } variable || !taken.Add(variable.Name.Key))
            {
                return null;
            }

            variables.Add(variable);
        }

        return variables;
    }

    private static Variable? ReadVariable(JsonElement element, int version)
    {
        // Before that version it was one more unknown property.
        var hasInterval = version > JsonProfileFormat.SecondVersion && IsPresent(element, "intervalMs");

        // These may be missing, so a value of another kind must not count as missing.
        if (IsPresent(element, "description") && Text(element, "description") is null
            || IsPresent(element, "decimals") && Number(element, "decimals") is null
            || hasInterval && Number(element, "intervalMs") is null)
        {
            return null;
        }

        return new StoredVariable(
            Name: Text(element, "name"),
            Description: Text(element, "description"),
            Area: Text(element, "area"),
            Address: Number(element, "address"),
            AddressBase: Number(element, "addressBase"),
            Interpretation: Text(element, "interpretation"),
            Order: Text(element, "order"),
            Bit: Number(element, "bit"),
            Registers: Number(element, "registers"),
            SwapsBytes: Flag(element, "swapsBytes"),
            Scale: Text(element, "scale"),
            Offset: Text(element, "offset"),
            Decimals: Number(element, "decimals"),
            Unit: Text(element, "unit"),
            IntervalMs: hasInterval ? Number(element, "intervalMs") : null,
            IsObserved: Flag(element, "observed")).ToVariable(VariableId.New());
    }

    private static bool IsPresent(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out _);

    private static bool? Flag(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;

    private static T? Valid<T>(JsonElement element, string property, Func<int, Result<T>> create)
        where T : class => Number(element, property) is { } number ? create(number).Value : null;

    private static string? Text(JsonElement element, string property)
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

    private static int? Number(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
            ? number
            : null;
}
