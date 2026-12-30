namespace OpenModbus.Application.Configuration;

/// <summary>Brings what is stored to the memory, once, before anything shows it.</summary>
public sealed class LoadConfiguration(Workspace workspace, IConfigurationStore store)
{
    public async Task ExecuteAsync(CancellationToken cancellationToken) =>
        workspace.Open(await store.LoadAsync(cancellationToken).ConfigureAwait(false));
}
