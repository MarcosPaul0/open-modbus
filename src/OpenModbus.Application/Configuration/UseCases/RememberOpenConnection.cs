using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>Remembers which connection is open, so that a start by the system goes on with it, also after a crash.</summary>
public sealed class RememberOpenConnection(Workspace workspace)
{
    /// <param name="connection">The one that is open now, or null when none is.</param>
    public Task<StorageFailure?> ExecuteAsync(ProfileId? connection)
    {
        if (workspace.LastOpen == connection)
        {
            return Task.FromResult<StorageFailure?>(null);
        }

        workspace.LastOpen = connection;

        // What it is when its turn comes, because the user may have opened another one in the meantime.
        return workspace.RunAloneAsync(() => workspace.CanSave
            ? workspace.WriteAsync(new() { LastOpen = new(workspace.LastOpen) })
            : Task.FromResult<StorageFailure?>(null));
    }
}
