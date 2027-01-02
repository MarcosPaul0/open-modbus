using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>A file that carries profiles from one computer to another.</summary>
public interface IProfileFile
{
    /// <returns>Why the file was not written, or null when it was. A file that was there before then stays as it was.</returns>
    Task<StorageFailure?> WriteAsync(string path, IReadOnlyList<ConnectionProfile> profiles, CancellationToken cancellationToken);

    Task<ProfileFileOutcome> ReadAsync(string path, CancellationToken cancellationToken);
}
