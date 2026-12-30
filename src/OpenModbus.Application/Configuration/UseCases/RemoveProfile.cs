using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>Removes a profile and its variables.</summary>
public sealed class RemoveProfile(Workspace workspace)
{
    public Task<StorageFailure?> ExecuteAsync(ConnectionProfile profile) =>
        workspace.RunAloneAsync(async () =>
        {
            var failure = await workspace.WriteAsync(new() { Removed = profile.Id }).ConfigureAwait(false);
            if (failure is null)
            {
                workspace.Remove(profile.Id);
            }

            return failure;
        });
}
