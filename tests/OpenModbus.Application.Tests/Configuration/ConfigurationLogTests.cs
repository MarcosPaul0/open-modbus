using OpenModbus.Application.Configuration;
using OpenModbus.Application.Diagnostics;

namespace OpenModbus.Application.Tests.Configuration;

public sealed class ConfigurationLogTests
{
    private readonly RecordingLog _log = new();

    [Fact(DisplayName = "LIVE-63 a configuration that cannot be read, or that is replaced, is in the log with its cause")]
    public async Task TellsFailedLoad()
    {
        Assert.Empty(await LoadAsync(new LoadOutcome.Empty()));
        Assert.Empty(await LoadAsync(new LoadOutcome.Loaded([], null)));
        Assert.Equal([new LogEntry.ConfigurationNotRead(StorageFailure.NewerVersion)], await LoadAsync(new LoadOutcome.Blocked(StorageFailure.NewerVersion)));
        Assert.Equal([new LogEntry.ConfigurationNotRead(StorageFailure.Damaged)], await LoadAsync(new LoadOutcome.Replaced("copy")));
    }

    [Theory(DisplayName = "LIVE-63 a change that cannot be stored is in the log with its cause, except a name in use, which the user corrects")]
    [InlineData(null, false)]
    [InlineData(StorageFailure.NameInUse, false)]
    [InlineData(StorageFailure.DiskFull, true)]
    public async Task TellsFailedWrite(StorageFailure? failure, bool isLogged)
    {
        using var workspace = new Workspace(new FakeStore(new LoadOutcome.Empty(), failure), _log);

        Assert.Equal(failure, await new SetLanguage(workspace).ExecuteAsync(Language.English));

        Assert.Equal(isLogged ? [new LogEntry.ConfigurationNotStored(failure!.Value)] : [], _log.Entries);
    }

    private static async Task<IReadOnlyList<LogEntry>> LoadAsync(LoadOutcome found)
    {
        var log = new RecordingLog();
        var store = new FakeStore(found, null);
        using var workspace = new Workspace(store, log);
        await new LoadConfiguration(workspace, store, log).ExecuteAsync(TestContext.Current.CancellationToken);
        Assert.Equal(found, workspace.Startup);
        return log.Entries;
    }

    private sealed class FakeStore(LoadOutcome found, StorageFailure? failure) : IConfigurationStore
    {
        public Task<LoadOutcome> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(found);

        public Task<StorageFailure?> WriteAsync(ConfigurationChange change, CancellationToken cancellationToken) => Task.FromResult(failure);
    }
}
