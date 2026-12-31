using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Settings;

/// <summary>What the user chose about the application itself.</summary>
internal sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SetLanguage _setLanguage;
    private readonly IErrorLog _log;
    private readonly IFolderOpener _folders;
    private readonly Localizer _localizer;

    // Whether the last choice was stored, once it ends.
    private Task<bool> _remembering = Task.FromResult(true);

    public SettingsViewModel(SetLanguage setLanguage, IErrorLog log, IFolderOpener folders, OperationMessage message, Localizer localizer)
    {
        (_setLanguage, _log, _folders, Message, _localizer) = (setLanguage, log, folders, message, localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(SelectedLanguage));
        };
    }

    /// <summary>The user is done with the settings.</summary>
    public event EventHandler? Left;

    public Texts Texts => _localizer.Texts;

    public OperationMessage Message { get; }

    public IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new(Language.BrazilianPortuguese, "Português (Brasil)"),
        new(Language.English, "English"),
    ];

    public LanguageOption SelectedLanguage
    {
        get => Languages.Single(option => option.Language == _localizer.Language);
        set
        {
            if (value.Language != _localizer.Language)
            {
                _localizer.Language = value.Language;
                _remembering = RememberAsync(value.Language);
            }
        }
    }

    public bool IsIdle => _remembering.IsCompleted;

    /// <summary>Ends when the last choice is stored, or when the reason why it is not is on screen.</summary>
    public Task WhenIdleAsync() => _remembering;

    public void Open() => Message.Clear();

    /// <summary>Returns to the list. A choice that could not be stored while the user was leaving is told here first.</summary>
    [RelayCommand]
    private async Task BackAsync()
    {
        if (IsIdle || await _remembering)
        {
            Left?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Shows the folder of the log in the program of the system or, when that is not possible, where it is.</summary>
    [RelayCommand]
    private async Task OpenLogFolderAsync()
    {
        Message.Clear();
        if (!await Task.Run(_log.CreateFolder) || !await _folders.OpenAsync(_log.Folder))
        {
            Message.ShowFailure(texts => texts.FolderNotOpened(_log.Folder));
        }
    }

    private async Task<bool> RememberAsync(Language language)
    {
        Message.Clear();
        if (await _setLanguage.ExecuteAsync(language) is not { } failure)
        {
            return true;
        }

        Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
        return false;
    }
}
