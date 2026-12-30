using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using OpenModbus.Desktop.Interaction;

namespace OpenModbus.Desktop.Shell;

/// <summary>Asks the operating system, through the main window, to show a folder.</summary>
internal sealed class WindowFolderOpener : IFolderOpener
{
    // It may go on while the window that it opened is on screen, and by then it did not fail.
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(5);

    public async Task<bool> OpenAsync(string path)
    {
        // The launcher of Avalonia says yes there as soon as this program starts, also when nothing shows the folder.
        if (OperatingSystem.IsLinux())
        {
            return await RunAsync("xdg-open", path, _patience);
        }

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

    /// <summary>Runs a program that opens a path.</summary>
    /// <returns>Whether it ended well, or still runs when the patience is over.</returns>
    internal static async Task<bool> RunAsync(string program, string path, TimeSpan patience)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(program, [path]) { UseShellExecute = false });
            if (process is null)
            {
                return false;
            }

            using var limit = new CancellationTokenSource(patience);
            try
            {
                await process.WaitForExitAsync(limit.Token);
            }
            catch (OperationCanceledException)
            {
                return true;
            }

            return process.ExitCode == 0;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            // The program is not installed.
            return false;
        }
    }
}
