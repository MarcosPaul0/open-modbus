using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Connections;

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

    public void Clear() => Set(null, isSuccess: false);

    public void ShowSuccess(Func<Texts, string> text) => Set(text, isSuccess: true);

    public void ShowFailure(Func<Texts, string> text) => Set(text, isSuccess: false);

    private void Set(Func<Texts, string>? text, bool isSuccess)
    {
        (_text, IsSuccess) = (text, isSuccess);
        OnPropertyChanged(nameof(IsSuccess));
        OnPropertyChanged(nameof(Text));
    }
}
