using System.Text.Encodings.Web;
using System.Text.Json;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Persistence;

internal sealed class JsonProfileFile : IProfileFile
{
    private const string Format = "openmodbus-profiles";
    private const int FormatVersion = 3;

    /// <summary>The version before variables existed.</summary>
    private const int FirstVersion = 1;

    /// <summary>The version before intervals and grouping existed.</summary>
    private const int SecondVersion = 2;

    private const string Tcp = "tcp";

    // A hundred connections of 500 variables take about a third of it. A larger file was chosen by mistake and would only fill the memory.
    private const long MaxBytes = 100_000_000;

    // The file is not part of a web page, so accents can stay readable.
    private static readonly JsonWriterOptions _options = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public async Task<StorageFailure?> WriteAsync(string path, IReadOnlyList<ConnectionProfile> profiles, CancellationToken cancellationToken)
    {
        // The new file takes the place of the old one only when it is complete.
        var unfinished = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(unfinished, FileMode.CreateNew, FileAccess.Write))
            {
                await using (var writer = new Utf8JsonWriter(stream, _options))
                {
                    Write(writer, profiles);
                }

                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(unfinished, path, overwrite: true);
            return null;
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            Discard(unfinished);
            return StorageFailures.Of(error);
        }
    }

    public async Task<ProfileFileOutcome> ReadAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaxBytes)
            {
                return new ProfileFileOutcome.NotAProfileFile();
            }

            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            return Read(document.RootElement);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            // The second one comes from a property whose name has half of a surrogate pair. Looking for any property then throws.
            return new ProfileFileOutcome.NotAProfileFile();
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            return new ProfileFileOutcome.CannotOpen(StorageFailures.Of(error));
        }
    }

    private static void Discard(string unfinished)
    {
        try
        {
            File.Delete(unfinished);
        }
        catch (Exception error) when (StorageFailures.IsExpected(error))
        {
            // The first failure is the one to report. Nothing reads this file again.
        }
    }

    private static void Write(Utf8JsonWriter writer, IReadOnlyList<ConnectionProfile> profiles)
    {
        writer.WriteStartObject();
        writer.WriteString("format", Format);
        writer.WriteNumber("version", FormatVersion);
        writer.WriteStartArray("profiles");
        foreach (var profile in profiles)
        {
            var settings = profile.Settings;
            writer.WriteStartObject();
            writer.WriteString("name", profile.Name.Value);
            writer.WriteString("type", Tcp);
            writer.WriteString("host", settings.Endpoint.Host.Value);
            writer.WriteNumber("port", settings.Endpoint.Port.Value);
            writer.WriteNumber("unitId", settings.Unit.Value);
            writer.WriteNumber("timeoutMs", settings.Timeout.Value);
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

    private static ProfileFileOutcome Read(JsonElement root)
    {
        if (Text(root, "format") != Format || Number(root, "version") is not (>= FirstVersion and var version))
        {
            return new ProfileFileOutcome.NotAProfileFile();
        }

        if (version > FormatVersion)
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
        Text(element, "type") == Tcp
        && ProfileName.Create(Text(element, "name")).Value is { } name
        && ServerHost.Create(Text(element, "host")).Value is { } host
        && Valid(element, "port", TcpPort.Create) is { } port
        && Valid(element, "unitId", UnitId.Create) is { } unit
        && Valid(element, "timeoutMs", ResponseTimeout.Create) is { } timeout
        && (version > SecondVersion ? ReadReading(element) : ReadingOptions.Default) is { } reading
        && (version > FirstVersion ? ReadVariables(element, version) : []) is { } variables
        && variables.All(variable => reading.Grouping.Allows(variable.Range))
            ? new(name, new(new(host, port), unit, timeout), reading, variables)
            : null;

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
        var hasInterval = version > SecondVersion && IsPresent(element, "intervalMs");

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
