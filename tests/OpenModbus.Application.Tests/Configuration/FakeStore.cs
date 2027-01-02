using OpenModbus.Application.Configuration;

namespace OpenModbus.Application.Tests.Configuration;

/// <summary>Keeps in memory what was asked to be written, or refuses it.</summary>
internal sealed class FakeStore(LoadOutcome found, StorageFailure? failure = null) : IConfigurationStore
{
    public StorageFailure? Failure { get; set; } = failure;

    public List<ConfigurationChange> Changes { get; } = [];

    public Task<LoadOutcome> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(found);

    public Task<StorageFailure?> WriteAsync(ConfigurationChange change, CancellationToken cancellationToken)
    {
        if (Failure is null)
        {
            Changes.Add(change);
        }

        return Task.FromResult(Failure);
    }
}
