using System.Text.Encodings.Web;
using System.Text.Json;
using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Infrastructure.Persistence;

/// <summary>The file of exported profiles on the disk. It is complete or it is not there.</summary>
internal sealed class JsonProfileFile : IProfileFile
{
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
                    JsonProfileWriter.Write(writer, profiles);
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
            return JsonProfileReader.Read(document.RootElement);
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
}
