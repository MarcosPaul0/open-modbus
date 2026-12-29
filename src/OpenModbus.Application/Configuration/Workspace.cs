using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>
/// The configuration of the user, in memory as it is stored. A change reaches the memory only after
/// the store confirms it, so that the list never shows what would be missing after reopening.
/// </summary>
public sealed class Workspace(IConfigurationStore store, IProfileFile file) : IDisposable
{
    private readonly SemaphoreSlim _oneWrite = new(1, 1);

    /// <summary>Every stored profile, by name.</summary>
    public IReadOnlyList<ConnectionProfile> Profiles { get; private set; } = [];

    /// <summary>The last profile that was selected.</summary>
    public ConnectionProfile? Selected { get; private set; }

    /// <summary>The language that the user chose, or null while the one of the system is in use.</summary>
    public Language? Language { get; private set; }

    /// <summary>What was found when the application opened.</summary>
    public LoadOutcome Startup { get; private set; } = new LoadOutcome.Empty();

    public bool CanSave => Startup is not LoadOutcome.Blocked;

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        Startup = await store.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (Startup is LoadOutcome.Loaded loaded)
        {
            Profiles = Sort(loaded.Profiles);
            Language = loaded.Language;
            Selected = Profiles.FirstOrDefault(profile => profile.Id == loaded.Selected);
        }
    }

    /// <param name="id">The profile to change, or null to create one.</param>
    public Task<SaveOutcome> SaveAsync(ProfileId? id, ProfileName name, TcpSettings settings) =>
        RunAloneAsync<SaveOutcome>(async () =>
        {
            if (Profiles.Any(other => other.Id != id && other.Name.Key == name.Key))
            {
                return new SaveOutcome.NameInUse();
            }

            return await PutAsync(new(id ?? ProfileId.New(), name, settings)).ConfigureAwait(false);
        });

    /// <param name="marker">What tells the copy from the original, in the language of the user.</param>
    public Task<SaveOutcome> DuplicateAsync(ConnectionProfile profile, string marker) =>
        RunAloneAsync(() => PutAsync(new(ProfileId.New(), profile.Name.FirstFree(marker, TakenKeys()), profile.Settings)));

    /// <summary>Removes a profile and selects the next one in the list, or the previous one after the last.</summary>
    public Task<StorageFailure?> RemoveAsync(ConnectionProfile profile) =>
        RunAloneAsync(async () =>
        {
            var index = Profiles.TakeWhile(other => other.Id != profile.Id).Count();
            var remaining = Profiles.Where(other => other.Id != profile.Id).ToList();
            var next = remaining.Count == 0 ? null : remaining[Math.Min(index, remaining.Count - 1)];
            var failure = await WriteAsync(new() { Removed = profile.Id, Selected = next?.Id }).ConfigureAwait(false);
            if (failure is null)
            {
                (Profiles, Selected) = (remaining, next);
            }

            return failure;
        });

    /// <param name="profile">The profile to export, or null for all of them.</param>
    public Task<StorageFailure?> ExportAsync(string path, ConnectionProfile? profile, CancellationToken cancellationToken) =>
        file.WriteAsync(path, profile is null ? Profiles : [profile], cancellationToken);

    /// <summary>Adds every profile of a file, or none. What is stored already and the selection stay as they are.</summary>
    public async Task<ImportOutcome> ImportAsync(string path, CancellationToken cancellationToken)
    {
        var outcome = await file.ReadAsync(path, cancellationToken).ConfigureAwait(false);
        if (outcome is not ProfileFileOutcome.Read(var imported))
        {
            return new ImportOutcome.Refused(outcome);
        }

        return await RunAloneAsync<ImportOutcome>(async () =>
        {
            var taken = TakenKeys();
            List<ConnectionProfile> added = [];
            foreach (var (name, settings) in imported)
            {
                var free = name.FirstFree("", taken);
                taken.Add(free.Key);
                added.Add(new(ProfileId.New(), free, settings));
            }

            if (await WriteAsync(new() { Put = added }).ConfigureAwait(false) is { } failure)
            {
                return new ImportOutcome.Failed(failure);
            }

            Profiles = Sort([.. Profiles, .. added]);
            return new ImportOutcome.Imported(added.Count);
        }).ConfigureAwait(false);
    }

    /// <summary>Remembers the profile that the next run opens with. The selection holds in this run even when it cannot be stored.</summary>
    public Task<StorageFailure?> SelectAsync(ConnectionProfile profile) =>
        RunAloneAsync(() =>
        {
            Selected = profile;
            return WriteAsync(new() { Selected = profile.Id });
        });

    /// <summary>Remembers the language for the next run. Where nothing can be stored, it holds in this run and that is no failure.</summary>
    public Task<StorageFailure?> SetLanguageAsync(Language language) =>
        RunAloneAsync(() =>
        {
            Language = language;
            return CanSave ? WriteAsync(new() { Language = language }) : Task.FromResult<StorageFailure?>(null);
        });

    public void Dispose() => _oneWrite.Dispose();

    /// <summary>Stores a profile and selects it, so that the profile on screen is the one that returns.</summary>
    private async Task<SaveOutcome> PutAsync(ConnectionProfile profile)
    {
        if (await WriteAsync(new() { Put = [profile], Selected = profile.Id }).ConfigureAwait(false) is { } failure)
        {
            return failure == StorageFailure.NameInUse ? new SaveOutcome.NameInUse() : new SaveOutcome.Failed(failure);
        }

        Profiles = Sort([.. Profiles.Where(other => other.Id != profile.Id), profile]);
        Selected = profile;
        return new SaveOutcome.Saved(profile);
    }

    private HashSet<string> TakenKeys() => [.. Profiles.Select(profile => profile.Name.Key)];

    // A write is short and must not stop halfway, so it takes no cancellation.
    private async Task<StorageFailure?> WriteAsync(ConfigurationChange change) =>
        Startup is LoadOutcome.Blocked(var failure) ? failure : await store.WriteAsync(change, CancellationToken.None).ConfigureAwait(false);

    private async Task<T> RunAloneAsync<T>(Func<Task<T>> operation)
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

    private static IReadOnlyList<ConnectionProfile> Sort(IEnumerable<ConnectionProfile> profiles) =>
        [.. profiles.OrderBy(profile => profile.Name.Key, StringComparer.Ordinal)];
}
