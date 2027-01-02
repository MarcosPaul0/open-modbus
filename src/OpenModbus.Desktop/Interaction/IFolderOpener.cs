namespace OpenModbus.Desktop.Interaction;

/// <summary>The program of the operating system that shows a folder.</summary>
internal interface IFolderOpener
{
    /// <returns>Whether the system opened it.</returns>
    Task<bool> OpenAsync(string path);
}
