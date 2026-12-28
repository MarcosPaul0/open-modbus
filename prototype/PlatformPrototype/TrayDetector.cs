namespace OpenModbus.PlatformPrototype;

/// <summary>Says whether the desktop shows tray icons right now. Unknown counts as no.</summary>
internal abstract class TrayDetector
{
    public bool IsAvailable { get; private set; }

    /// <summary>Raised on the thread that called <see cref="StartAsync"/>.</summary>
    public event Action? Changed;

    public static TrayDetector For(PlatformID system) =>
        system == PlatformID.Win32NT || OperatingSystem.IsMacOS() ? new AlwaysAvailableTray() : new LinuxTrayDetector();

    public abstract Task StartAsync();

    protected void Set(bool available)
    {
        if (IsAvailable != available)
        {
            IsAvailable = available;
            Changed?.Invoke();
        }
    }
}
