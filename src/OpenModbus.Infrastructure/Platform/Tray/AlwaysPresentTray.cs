using OpenModbus.Application.Background;

namespace OpenModbus.Infrastructure.Platform;

/// <summary>On Windows and macOS the tray is part of the system.</summary>
internal sealed class AlwaysPresentTray : ITrayPresence
{
    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public bool IsAvailable => true;

    public Task StartAsync() => Task.CompletedTask;
}
