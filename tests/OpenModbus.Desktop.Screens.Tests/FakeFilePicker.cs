using OpenModbus.Desktop.Screens.Connections;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>Stands for the window of the operating system, which does not open without a display.</summary>
internal sealed class FakeFilePicker : IFilePicker
{
    /// <summary>What the user chooses next. Null closes the window without choosing.</summary>
    public string? Choice { get; set; }

    public bool IsUnavailable { get; set; }

    public string? SuggestedName { get; private set; }

    public Task<string?> PickSaveAsync(string title, string suggestedName)
    {
        SuggestedName = suggestedName;
        return PickOpenAsync(title);
    }

    public Task<string?> PickOpenAsync(string title) =>
        IsUnavailable ? Task.FromException<string?>(new FilePickerUnavailableException()) : Task.FromResult(Choice);
}
