using OpenModbus.Application.Background;

namespace OpenModbus.Desktop.Tests;

/// <summary>A desktop that shows no icons.</summary>
internal sealed class AbsentTray : ITrayPresence
{
    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public bool IsAvailable => false;

    public Task StartAsync() => Task.CompletedTask;
}
