using OpenModbus.Application.Diagnostics;

namespace OpenModbus.Application.Configuration;

/// <summary>Brings what is stored to the memory, once, before anything shows it.</summary>
public sealed class LoadConfiguration(Workspace workspace, IConfigurationStore store, IErrorLog log)
{
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var found = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
        StorageFailure? failure = found switch
        {
            LoadOutcome.Blocked(var reason) => reason,
            LoadOutcome.Replaced => StorageFailure.Damaged,
            _ => null,
        };
        if (failure is { } cause)
        {
            log.Write(new LogEntry.ConfigurationNotRead(cause));
        }

        workspace.Open(found);
    }
}
