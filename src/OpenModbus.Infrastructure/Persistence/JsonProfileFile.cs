using System.Text.Encodings.Web;
using System.Text.Json;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Persistence;

internal sealed class JsonProfileFile : IProfileFile
{
    private const string Format = "openmodbus-profiles";
    private const int FormatVersion = 1;
    private const string Tcp = "tcp";

    // Thousands of profiles take less. A larger file was chosen by mistake and would only fill the memory.
    private const long MaxBytes = 10_000_000;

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
        foreach (var (_, name, settings) in profiles)
        {
            writer.WriteStartObject();
            writer.WriteString("name", name.Value);
            writer.WriteString("type", Tcp);
            writer.WriteString("host", settings.Endpoint.Host.Value);
            writer.WriteNumber("port", settings.Endpoint.Port.Value);
            writer.WriteNumber("unitId", settings.Unit.Value);
            writer.WriteNumber("timeoutMs", settings.Timeout.Value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static ProfileFileOutcome Read(JsonElement root)
    {
        if (Text(root, "format") != Format || Number(root, "version") is not (>= FormatVersion and var version))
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
            if (ReadProfile(element) is not { } profile)
            {
                return new ProfileFileOutcome.InvalidProfile(index + 1, ProfileName.Create(Text(element, "name")).Value?.Value);
            }

            imported.Add(profile);
        }

        return imported.Count == 0 ? new ProfileFileOutcome.NoProfile() : new ProfileFileOutcome.Read(imported);
    }

    private static ImportedProfile? ReadProfile(JsonElement element) =>
        Text(element, "type") == Tcp
        && ProfileName.Create(Text(element, "name")).Value is { } name
        && ServerHost.Create(Text(element, "host")).Value is { } host
        && Valid(element, "port", TcpPort.Create) is { } port
        && Valid(element, "unitId", UnitId.Create) is { } unit
        && Valid(element, "timeoutMs", ResponseTimeout.Create) is { } timeout
            ? new(name, new(new(host, port), unit, timeout))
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
