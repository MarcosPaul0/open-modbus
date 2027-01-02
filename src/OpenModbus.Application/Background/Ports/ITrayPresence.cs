namespace OpenModbus.Application.Background;

/// <summary>Whether the desktop shows icons in a tray now, which is the way back to a hidden window.</summary>
public interface ITrayPresence
{
    /// <summary>False until the system says that there is one.</summary>
    bool IsAvailable { get; }

    /// <summary><see cref="IsAvailable"/> is another now. It comes from any thread.</summary>
    event EventHandler? Changed;

    /// <summary>Starts to follow the tray. It never fails.</summary>
    /// <returns>Ends with the first answer of the system, or when it takes too long.</returns>
    Task StartAsync();
}
