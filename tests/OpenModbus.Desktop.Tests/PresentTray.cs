using OpenModbus.Application.Background;

namespace OpenModbus.Desktop.Tests;

/// <summary>A tray that does not depend on the desktop of whoever runs the tests.</summary>
internal sealed class PresentTray : ITrayPresence
{
    public event EventHandler? Changed
    {
        add { }
        remove { }
    }

    public bool IsAvailable => true;

    public Task StartAsync() => Task.CompletedTask;
}
