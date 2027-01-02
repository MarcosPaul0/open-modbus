using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>Stores a copy of a profile, with its variables and alerts, under the first free name.</summary>
public sealed class DuplicateProfile(Workspace workspace)
{
    /// <param name="marker">What tells the copy from the original, in the language of the user.</param>
    public Task<SaveOutcome> ExecuteAsync(ConnectionProfile profile, string marker) =>
        workspace.RunAloneAsync(() =>
        {
            var copy = profile.Copy(profile.Name.FirstFree(marker, workspace.TakenKeys()));
            return workspace.PutAsync(copy, ConfigurationChange.Adding([copy]));
        });
}
