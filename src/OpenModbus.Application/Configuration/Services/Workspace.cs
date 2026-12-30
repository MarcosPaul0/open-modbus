using OpenModbus.Domain;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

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
        }
    }

    /// <param name="id">The profile to change, or null to create one.</param>
    public Task<SaveOutcome> SaveAsync(ProfileId? id, ProfileName name, TcpSettings settings, ReadingOptions reading) =>
        RunAloneAsync<SaveOutcome>(async () =>
        {
            if (Profiles.Any(other => other.Id != id && other.Name.Key == name.Key))
            {
                return new SaveOutcome.NameInUse();
            }

            var stored = Profiles.FirstOrDefault(profile => profile.Id == id);
            if (stored?.LargerThan(reading.Grouping) is { } variable)
            {
                return new SaveOutcome.VariableTooLarge(variable);
            }

            var profile = (stored ?? new(id ?? ProfileId.New(), name, settings)) with { Name = name, Settings = settings, Reading = reading };
            return await PutAsync(profile, new() { Put = [profile] }).ConfigureAwait(false);
        });

    /// <summary>Adds a variable to a profile, or replaces the one with the same ID.</summary>
    public Task<SaveVariableOutcome> SaveVariableAsync(ProfileId owner, Variable variable) =>
        RunAloneAsync<SaveVariableOutcome>(async () =>
        {
            var stored = Profiles.Single(profile => profile.Id == owner);
            var result = stored.With(variable);
            if (result.Value is not { } changed)
            {
                return result.Error switch
                {
                    InputError.LargerThanLimit => new SaveVariableOutcome.LargerThanLimit(),
                    InputError.SameVariable => new SaveVariableOutcome.AlreadyExists(stored.TwinOf(variable)!),
                    _ => new SaveVariableOutcome.NameInUse(),
                };
            }

            if (await WriteAsync(new() { PutVariables = [new(owner, variable)] }).ConfigureAwait(false) is { } failure)
            {
                return failure == StorageFailure.NameInUse ? new SaveVariableOutcome.NameInUse() : new SaveVariableOutcome.Failed(failure);
            }

            Replace(changed);
            return new SaveVariableOutcome.Saved(changed);
        });

    public Task<SaveVariableOutcome> RemoveVariableAsync(ProfileId owner, VariableId id) =>
        RunAloneAsync<SaveVariableOutcome>(async () =>
        {
            if (await WriteAsync(new() { RemovedVariable = id }).ConfigureAwait(false) is { } failure)
            {
                return new SaveVariableOutcome.Failed(failure);
            }

            var changed = Profiles.Single(profile => profile.Id == owner).Without(id);
            Replace(changed);
            return new SaveVariableOutcome.Saved(changed);
        });

    /// <param name="marker">What tells the copy from the original, in the language of the user.</param>
    public Task<SaveOutcome> DuplicateAsync(ConnectionProfile profile, string marker) =>
        RunAloneAsync(() =>
        {
            var copy = profile.Copy(profile.Name.FirstFree(marker, TakenKeys()));
            return PutAsync(copy, Adding([copy]));
        });

    public Task<StorageFailure?> RemoveAsync(ConnectionProfile profile) =>
        RunAloneAsync(async () =>
        {
            var failure = await WriteAsync(new() { Removed = profile.Id }).ConfigureAwait(false);
            if (failure is null)
            {
                Profiles = [.. Profiles.Where(other => other.Id != profile.Id)];
            }

            return failure;
        });

    /// <param name="profile">The profile to export, or null for all of them.</param>
    public Task<StorageFailure?> ExportAsync(string path, ConnectionProfile? profile, CancellationToken cancellationToken) =>
        file.WriteAsync(path, profile is null ? Profiles : [profile], cancellationToken);

    /// <summary>Adds every profile of a file, or none. What is stored already stays as it is.</summary>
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
            foreach (var (name, settings, reading, variables) in imported)
            {
                var free = name.FirstFree("", taken);
                taken.Add(free.Key);
                added.Add(new(ProfileId.New(), free, settings) { Reading = reading, Variables = variables });
            }

            if (await WriteAsync(Adding(added)).ConfigureAwait(false) is { } failure)
            {
                return new ImportOutcome.Failed(failure);
            }

            Profiles = Sort([.. Profiles, .. added]);
            return new ImportOutcome.Imported(added.Count);
        }).ConfigureAwait(false);
    }

    /// <summary>Remembers the language for the next run. Where nothing can be stored, it holds in this run and that is no failure.</summary>
    public Task<StorageFailure?> SetLanguageAsync(Language language) =>
        RunAloneAsync(() =>
        {
            Language = language;
            return CanSave ? WriteAsync(new() { Language = language }) : Task.FromResult<StorageFailure?>(null);
        });

    public void Dispose() => _oneWrite.Dispose();

    private async Task<SaveOutcome> PutAsync(ConnectionProfile profile, ConfigurationChange change)
    {
        if (await WriteAsync(change).ConfigureAwait(false) is { } failure)
        {
            return failure == StorageFailure.NameInUse ? new SaveOutcome.NameInUse() : new SaveOutcome.Failed(failure);
        }

        Replace(profile);
        return new SaveOutcome.Saved(profile);
    }

    /// <summary>What stores new profiles together with their variables, all of them or none.</summary>
    private static ConfigurationChange Adding(IReadOnlyList<ConnectionProfile> profiles) => new()
    {
        Put = profiles,
        PutVariables = [.. profiles.SelectMany(profile => profile.Variables, (profile, variable) => new OwnedVariable(profile.Id, variable))],
    };

    private void Replace(ConnectionProfile profile) => Profiles = Sort([.. Profiles.Where(other => other.Id != profile.Id), profile]);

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
