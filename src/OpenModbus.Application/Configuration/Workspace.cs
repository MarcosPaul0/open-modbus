using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Configuration;

/// <summary>
/// The configuration of the user, in memory as it is stored. A change reaches the memory only after
/// the store confirms it, so that the list never shows what would be missing after reopening.
/// </summary>
public sealed class Workspace(IConfigurationStore store) : IDisposable
{
    private readonly SemaphoreSlim _oneWrite = new(1, 1);

    /// <summary>Every stored profile, by name.</summary>
    public IReadOnlyList<ConnectionProfile> Profiles { get; private set; } = [];

    /// <summary>The last profile that was selected.</summary>
    public ConnectionProfile? Selected { get; private set; }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        if (await store.LoadAsync(cancellationToken).ConfigureAwait(false) is LoadOutcome.Loaded loaded)
        {
            Profiles = Sort(loaded.Profiles);
            Selected = Profiles.FirstOrDefault(profile => profile.Id == loaded.Selected);
        }
    }

    /// <param name="id">The profile to change, or null to create one.</param>
    public Task<SaveOutcome> SaveAsync(ProfileId? id, ProfileName name, TcpSettings settings) =>
        RunAloneAsync<SaveOutcome>(async () =>
        {
            var profile = new ConnectionProfile(id ?? ProfileId.New(), name, settings);
            if (await WriteAsync(new() { Put = [profile], Selected = profile.Id }).ConfigureAwait(false) is { } failure)
            {
                return new SaveOutcome.Failed(failure);
            }

            Profiles = Sort([.. Profiles.Where(other => other.Id != profile.Id), profile]);
            Selected = profile;
            return new SaveOutcome.Saved(profile);
        });

    public void Dispose() => _oneWrite.Dispose();

    // A write is short and must not stop halfway, so it takes no cancellation.
    private Task<StorageFailure?> WriteAsync(ConfigurationChange change) => store.WriteAsync(change, CancellationToken.None);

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
