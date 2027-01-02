using OpenModbus.Application.Alerts;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>
/// The configuration of the user, in memory as it is stored. The use cases change it, one at a time. A change
/// reaches the memory only after the store confirms it, so that the list never shows what would be missing after reopening.
/// </summary>
public sealed class Workspace(IConfigurationStore store, IErrorLog log) : IDisposable
{
    private readonly SemaphoreSlim _oneWrite = new(1, 1);

    /// <summary>Every stored profile, by name.</summary>
    public IReadOnlyList<ConnectionProfile> Profiles { get; private set; } = [];

    /// <summary>The language that the user chose, or null while the one of the system is in use.</summary>
    public Language? Language { get; internal set; }

    /// <summary>The connection on screen or, before the first one of this run, the one of the last run. Null while there is none.</summary>
    public ProfileId? LastOpen { get; internal set; }

    /// <summary>Whether the user was told that the application goes on without its window.</summary>
    public bool HasToldBackground { get; internal set; }

    /// <summary>What was found when the application opened.</summary>
    public LoadOutcome Startup { get; private set; } = new LoadOutcome.Empty();

    public bool CanSave => Startup is not LoadOutcome.Blocked;

    public void Dispose() => _oneWrite.Dispose();

    /// <summary>Starts from what was found in the store.</summary>
    internal void Open(LoadOutcome found)
    {
        Startup = found;
        if (found is LoadOutcome.Loaded loaded)
        {
            Profiles = Sort(loaded.Profiles);
            Language = loaded.Language;
            LastOpen = loaded.LastOpen;
            HasToldBackground = loaded.HasToldBackground;
        }
    }

    /// <summary>Runs an operation when no other one is running, so that what it checks is still true when it writes.</summary>
    internal async Task<T> RunAloneAsync<T>(Func<Task<T>> operation)
    {
        await _oneWrite.WaitAsync().ConfigureAwait(false);
        try
        {
            return await operation().ConfigureAwait(false);
        }
        finally
        {
            _oneWrite.Release();
        }
    }

    // A write is short and must not stop halfway, so it takes no cancellation.
    internal async Task<StorageFailure?> WriteAsync(ConfigurationChange change)
    {
        var failure = Startup is LoadOutcome.Blocked(var known) ? known : await store.WriteAsync(change, CancellationToken.None).ConfigureAwait(false);

        // A name in use is something to correct in the form, and not an error.
        if (failure is { } reason and not StorageFailure.NameInUse)
        {
            // While the store is blocked this is still the thread of the interface.
            await Task.Run(() => log.Write(new LogEntry.ConfigurationNotStored(reason))).ConfigureAwait(false);
        }

        return failure;
    }

    /// <summary>Writes a change and then shows the profile that it stored.</summary>
    internal async Task<SaveOutcome> PutAsync(ConnectionProfile profile, ConfigurationChange change)
    {
        if (await WriteAsync(change).ConfigureAwait(false) is { } failure)
        {
            return failure == StorageFailure.NameInUse ? new SaveOutcome.NameInUse() : new SaveOutcome.Failed(failure);
        }

        Replace(profile);
        return new SaveOutcome.Saved(profile);
    }

    /// <summary>The same for a change of the alerts of a profile.</summary>
    internal async Task<SaveAlertOutcome> PutAlertsAsync(ConnectionProfile profile, ConfigurationChange change)
    {
        if (await WriteAsync(change).ConfigureAwait(false) is { } failure)
        {
            return failure == StorageFailure.NameInUse ? new SaveAlertOutcome.NameInUse() : new SaveAlertOutcome.Failed(failure);
        }

        Replace(profile);
        return new SaveAlertOutcome.Saved(profile);
    }

    internal void Add(IEnumerable<ConnectionProfile> added) => Profiles = Sort([.. Profiles, .. added]);

    internal void Replace(ConnectionProfile profile) => Profiles = Sort([.. Profiles.Where(other => other.Id != profile.Id), profile]);

    internal void Remove(ProfileId id) => Profiles = [.. Profiles.Where(other => other.Id != id)];

    internal HashSet<string> TakenKeys() => [.. Profiles.Select(profile => profile.Name.Key)];

    private static IReadOnlyList<ConnectionProfile> Sort(IEnumerable<ConnectionProfile> profiles) =>
        [.. profiles.OrderBy(profile => profile.Name.Key, StringComparer.Ordinal)];
}
