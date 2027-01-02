namespace OpenModbus.Desktop.Shell;

/// <summary>It has a thread of its own, because what hangs may be the one of the interface.</summary>
internal sealed class ProcessExitDeadline : IExitDeadline
{
    // Less than the 5 s that the user may wait for, because the end of the process takes some time, too.
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(4);

    public void Start() => new Thread(() =>
    {
        Thread.Sleep(_patience);
        Environment.Exit(0);
    })
    {
        IsBackground = true,
        Name = "Exit deadline",
    }.Start();
}
