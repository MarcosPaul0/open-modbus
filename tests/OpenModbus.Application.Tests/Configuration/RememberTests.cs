using OpenModbus.Application.Configuration;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Tests.Configuration;

public sealed class RememberTests
{
    private readonly RecordingLog _log = new();

    [Fact(DisplayName = "BACK-43 opening and leaving a connection are stored, and nothing is stored when nothing changed")]
    public async Task StoresChanges()
    {
        var store = new FakeStore(new LoadOutcome.Empty());
        using var workspace = new Workspace(store, _log);
        var remember = new RememberOpenConnection(workspace);
        var id = ProfileId.New();

        await remember.ExecuteAsync(null);
        await remember.ExecuteAsync(id);
        await remember.ExecuteAsync(id);
        await remember.ExecuteAsync(null);

        Assert.Equal([new(id), new(null)], store.Changes.Select(change => change.LastOpen!));
    }

    [Fact(DisplayName = "BACK-43 when the writes wait for their turn the last one stores what is open then, and the end waits for all of them")]
    public async Task StoresWhatIsOpenThen()
    {
        var store = new FakeStore(new LoadOutcome.Empty());
        using var workspace = new Workspace(store, _log);
        var remember = new RememberOpenConnection(workspace);
        var (first, last) = (ProfileId.New(), ProfileId.New());
        var turn = new TaskCompletionSource<bool>();
        var busy = workspace.RunAloneAsync(() => turn.Task);

        _ = remember.ExecuteAsync(first);
        _ = remember.ExecuteAsync(last);
        var finished = new FinishWriting(workspace).ExecuteAsync();
        Assert.False(finished.IsCompleted);
        turn.SetResult(true);
        await busy;
        await finished;

        Assert.Equal([new(last), new(last)], store.Changes.Select(change => change.LastOpen!));
    }

    [Fact(DisplayName = "BACK-21 BACK-43 where nothing can be stored both hold in this run, without an error")]
    public async Task HoldsWithoutStore()
    {
        var found = new LoadOutcome.Blocked(StorageFailure.NewerVersion);
        var store = new FakeStore(found);
        using var workspace = new Workspace(store, _log);
        workspace.Open(found);
        var id = ProfileId.New();

        Assert.Null(await new RememberOpenConnection(workspace).ExecuteAsync(id));
        Assert.Null(await new RememberToldBackground(workspace).ExecuteAsync());

        Assert.Equal((id, true), (workspace.LastOpen, workspace.HasToldBackground));
        Assert.Empty(store.Changes);
        Assert.Empty(_log.Entries);
    }

    [Fact(DisplayName = "BACK-43 a write that fails is in the log")]
    public async Task TellsFailure()
    {
        using var workspace = new Workspace(new FakeStore(new LoadOutcome.Empty(), StorageFailure.DiskFull), _log);

        Assert.Equal(StorageFailure.DiskFull, await new RememberOpenConnection(workspace).ExecuteAsync(ProfileId.New()));

        Assert.Single(_log.Entries);
    }
}
