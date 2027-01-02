namespace OpenModbus.Application.Configuration;

/// <summary>Remembers the language for the next run. Where nothing can be stored, it holds in this run and that is no failure.</summary>
public sealed class SetLanguage(Workspace workspace)
{
    public Task<StorageFailure?> ExecuteAsync(Language language) =>
        workspace.RunAloneAsync(() =>
        {
            workspace.Language = language;
            return workspace.CanSave ? workspace.WriteAsync(new() { Language = language }) : Task.FromResult<StorageFailure?>(null);
        });
}
