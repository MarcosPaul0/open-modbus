using OpenModbus.Application.Background;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>Plays the tray of the desktop, which a test takes away and gives back.</summary>
internal sealed class FakeTray : ITrayPresence
{
    private bool _isAvailable = true;

    public event EventHandler? Changed;

    public bool IsAvailable
    {
        get => _isAvailable;
        set
        {
            _isAvailable = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public Task StartAsync() => Task.CompletedTask;
}
