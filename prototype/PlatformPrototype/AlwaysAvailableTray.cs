namespace OpenModbus.PlatformPrototype;

/// <summary>On Windows and macOS the tray is part of the system.</summary>
internal sealed class AlwaysAvailableTray : TrayDetector
{
    public override Task StartAsync()
    {
        Set(true);
        return Task.CompletedTask;
    }
}
