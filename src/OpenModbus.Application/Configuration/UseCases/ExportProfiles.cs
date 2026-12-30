using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>Writes profiles to a file that the user chose.</summary>
public sealed class ExportProfiles(Workspace workspace, IProfileFile file)
{
    /// <param name="profile">The profile to export, or null for all of them.</param>
    public Task<StorageFailure?> ExecuteAsync(string path, ConnectionProfile? profile, CancellationToken cancellationToken) =>
        file.WriteAsync(path, profile is null ? workspace.Profiles : [profile], cancellationToken);
}
