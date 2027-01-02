using OpenModbus.Desktop.Interaction;

namespace OpenModbus.Desktop.Screens.Tests;

/// <summary>Stands for the window of the operating system, which does not open without a display.</summary>
internal sealed class FakeFilePicker : IFilePicker
{
    /// <summary>What the user chooses next. Null closes the window without choosing.</summary>
    public string? Choice { get; set; }

    public bool IsUnavailable { get; set; }

    /// <summary>Ends when the user chooses, which mostly is at once.</summary>
    public Task Waits { get; set; } = Task.CompletedTask;

    public string? SuggestedName { get; private set; }

    public Task<string?> PickSaveAsync(string title, string suggestedName)
    {
        SuggestedName = suggestedName;
        return PickOpenAsync(title);
    }

    public async Task<string?> PickOpenAsync(string title)
    {
        await Waits;
        return IsUnavailable ? throw new FilePickerUnavailableException() : Choice;
    }
}
