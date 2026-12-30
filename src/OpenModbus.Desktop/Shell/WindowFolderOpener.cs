using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using OpenModbus.Desktop.Interaction;

namespace OpenModbus.Desktop.Shell;

/// <summary>Asks the operating system, through the main window, to show a folder.</summary>
internal sealed class WindowFolderOpener : IFolderOpener
{
    public async Task<bool> OpenAsync(string path)
    {
        if ((Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow is not { } window)
        {
            return false;
        }

        try
        {
            return await window.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
        }
        catch (Exception)
        {
            // Each system fails in its own way, and none of them is a reason to end the application.
            return false;
        }
    }
}
