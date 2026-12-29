using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using OpenModbus.Desktop.Screens.Connections;

namespace OpenModbus.Desktop.Shell;

/// <summary>Shows the file picker of the operating system over the main window.</summary>
internal sealed class WindowFilePicker : IFilePicker
{
    private static readonly FilePickerFileType _json = new("JSON")
    {
        Patterns = ["*.json"],
        MimeTypes = ["application/json"],
        AppleUniformTypeIdentifiers = ["public.json"],
    };

    public Task<string?> PickSaveAsync(string title, string suggestedName) => PickAsync(async storage =>
    {
        if (!storage.CanSave)
        {
            throw new FilePickerUnavailableException();
        }

        return await storage.SaveFilePickerAsync(new()
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = "json",
            FileTypeChoices = [_json],
        });
    });

    public Task<string?> PickOpenAsync(string title) => PickAsync(async storage =>
    {
        if (!storage.CanOpen)
        {
            throw new FilePickerUnavailableException();
        }

        var files = await storage.OpenFilePickerAsync(new() { Title = title, FileTypeFilter = [_json, FilePickerFileTypes.All] });
        return files.Count == 0 ? null : files[0];
    });

    private static async Task<string?> PickAsync(Func<IStorageProvider, Task<IStorageFile?>> pick)
    {
        var window = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow
            ?? throw new FilePickerUnavailableException();
        try
        {
            using var file = await pick(window.StorageProvider);
            return file is null ? null : file.TryGetLocalPath() ?? throw new FilePickerUnavailableException();
        }
        catch (Exception error) when (error is not FilePickerUnavailableException)
        {
            // Each system fails in its own way, and none of them is a reason to end the application.
            throw new FilePickerUnavailableException(error);
        }
    }
}
