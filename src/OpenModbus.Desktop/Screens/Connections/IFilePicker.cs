namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>The window of the operating system where the user chooses a file.</summary>
internal interface IFilePicker
{
    /// <returns>The path to write to, or null when the user gave up.</returns>
    /// <exception cref="FilePickerUnavailableException">The system cannot show it, or the choice is not a file of this computer.</exception>
    Task<string?> PickSaveAsync(string title, string suggestedName);

    /// <returns>The path to read, or null when the user gave up.</returns>
    /// <exception cref="FilePickerUnavailableException">The system cannot show it, or the choice is not a file of this computer.</exception>
    Task<string?> PickOpenAsync(string title);
}
