namespace OpenModbus.Application.Configuration;

/// <summary>Remembers that the user was told that the application goes on without its window, which is told only once.</summary>
public sealed class RememberToldBackground(Workspace workspace)
{
    public Task<StorageFailure?> ExecuteAsync()
    {
        workspace.HasToldBackground = true;
        return workspace.RunAloneAsync(() => workspace.CanSave
            ? workspace.WriteAsync(new() { ToldBackground = true })
            : Task.FromResult<StorageFailure?>(null));
    }
}
