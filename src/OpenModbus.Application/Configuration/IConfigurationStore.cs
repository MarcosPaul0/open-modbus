namespace OpenModbus.Application.Configuration;

/// <summary>Keeps the configuration of the user between two runs of the application.</summary>
public interface IConfigurationStore
{
    Task<LoadOutcome> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Stores the whole change or nothing of it.</summary>
    /// <returns>Why nothing was stored, or null when everything was.</returns>
    Task<StorageFailure?> WriteAsync(ConfigurationChange change, CancellationToken cancellationToken);
}
