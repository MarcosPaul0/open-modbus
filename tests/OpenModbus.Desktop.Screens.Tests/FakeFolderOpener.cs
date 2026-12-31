using OpenModbus.Desktop.Interaction;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>Stands for the program of the operating system that shows folders.</summary>
internal sealed class FakeFolderOpener : IFolderOpener
{
    public bool IsUnavailable { get; set; }

    /// <summary>Whether the folder existed when the system was asked to show it.</summary>
    public bool Existed { get; private set; }

    public string? Opened { get; private set; }

    public Task<bool> OpenAsync(string path)
    {
        (Opened, Existed) = (path, Directory.Exists(path));
        return Task.FromResult(!IsUnavailable);
    }
}
