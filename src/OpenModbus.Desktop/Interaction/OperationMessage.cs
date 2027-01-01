using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Interaction;

/// <summary>What happened to the last operation, in the language in use.</summary>
internal sealed class OperationMessage : ObservableObject
{
    private readonly Localizer _localizer;
    private Func<Texts, string>? _text;

    public OperationMessage(Localizer localizer)
    {
        _localizer = localizer;
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Text));
    }

    public string? Text => _text?.Invoke(_localizer.Texts);

    /// <summary>Whether <see cref="Text"/> tells that the operation worked, and not why it failed.</summary>
    public bool IsSuccess { get; private set; }

    /// <summary>Whether <see cref="Text"/> only tells what the user did, which is neither a success nor a failure.</summary>
    public bool IsNote { get; private set; }

    public void Clear() => Set(null, isSuccess: false);

    public void ShowSuccess(Func<Texts, string> text) => Set(text, isSuccess: true);

    public void ShowFailure(Func<Texts, string> text) => Set(text, isSuccess: false);

    public void ShowNote(Func<Texts, string> text) => Set(text, isSuccess: false, isNote: true);

    private void Set(Func<Texts, string>? text, bool isSuccess, bool isNote = false)
    {
        (_text, IsSuccess, IsNote) = (text, isSuccess, isNote);
        OnPropertyChanged(nameof(IsSuccess));
        OnPropertyChanged(nameof(IsNote));
        OnPropertyChanged(nameof(Text));
    }
}
