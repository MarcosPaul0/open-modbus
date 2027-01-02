namespace OpenModbus.Application.Configuration;

/// <summary>Waits for what is being stored, so that the application does not end before it.</summary>
public sealed class FinishWriting(Workspace workspace)
{
    // The writes go one at a time and in order, so this turn comes after every one that was asked before.
    public Task ExecuteAsync() => workspace.RunAloneAsync(() => Task.FromResult(true));
}
