using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Background;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Diagnostics;
using OpenModbus.Application.Notifications;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Settings;

/// <summary>What the user chose about the application itself.</summary>
internal sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SetLanguage _setLanguage;
    private readonly ISystemStart _systemStart;
    private readonly IErrorLog _log;
    private readonly IFolderOpener _folders;
    private readonly NotificationSender _notifications;
    private readonly NotificationWriter _writer;
    private readonly Localizer _localizer;

    // Whether the last choice was stored, once it ends.
    private Task<bool> _remembering = Task.FromResult(true);
    private bool _startsWithSystem;

    public SettingsViewModel(
        SetLanguage setLanguage,
        ISystemStart systemStart,
        IErrorLog log,
        IFolderOpener folders,
        NotificationSender notifications,
        NotificationWriter writer,
        ExitRequest exit,
        OperationMessage message,
        Localizer localizer)
    {
        (_setLanguage, _systemStart, _log, _folders, _notifications, _writer, Exit, Message, _localizer) = (setLanguage, systemStart, log, folders, notifications, writer, exit, message, localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(Version));
            OnPropertyChanged(nameof(SelectedLanguage));
        };
    }

    /// <summary>The user is done with the settings.</summary>
    public event EventHandler? Left;

    public Texts Texts => _localizer.Texts;

    /// <summary>The one of the package, which a report of an error needs.</summary>
    public string Version => Texts.Version(typeof(SettingsViewModel).Assembly.GetName().Version!.ToString(3));

    public OperationMessage Message { get; }

    public ExitRequest Exit { get; }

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
                _remembering = RememberAsync(_remembering, value.Language);
            }
        }
    }

    /// <summary>As the system has it, which may refuse a change.</summary>
    public bool StartsWithSystem
    {
        get => _startsWithSystem;
        set
        {
            if (SetProperty(ref _startsWithSystem, value))
            {
                _remembering = RegisterAsync(_remembering, value);
            }
        }
    }

    public bool IsIdle => _remembering.IsCompleted;

    /// <summary>Ends when the last choice is stored, or when the reason why it is not is on screen.</summary>
    public Task WhenIdleAsync() => _remembering;

    public void Open()
    {
        Message.Clear();
        _remembering = ShowSystemStartAsync();
    }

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

    /// <summary>Tells whether the system accepted it, because only the user can tell whether it appeared.</summary>
    [RelayCommand]
    private async Task SendTestNotificationAsync()
    {
        Message.Clear();
        if (await _notifications.SendAsync(_writer.WriteTest) is { } failure)
        {
            Message.ShowFailure(texts => texts.NotificationNotSent(failure));
        }
        else
        {
            Message.ShowSuccess(texts => texts.NotificationAccepted);
        }
    }

    // Each system keeps it in a file or in a registry of its own, which this thread must not wait for.
    private async Task<bool> RegisterAsync(Task previous, bool isEnabled)
    {
        Message.Clear();
        await previous;
        var hasChanged = await Task.Run(() => _systemStart.Set(isEnabled));
        if (!hasChanged)
        {
            Message.ShowFailure(texts => texts.SystemStartNotChanged(isEnabled));
        }

        await ShowSystemStartAsync();
        return hasChanged;
    }

    /// <returns>Always true, because there was nothing to store.</returns>
    private async Task<bool> ShowSystemStartAsync()
    {
        var isEnabled = await Task.Run(_systemStart.IsEnabled);
        SetProperty(ref _startsWithSystem, isEnabled, nameof(StartsWithSystem));
        return true;
    }

    private async Task<bool> RememberAsync(Task previous, Language language)
    {
        Message.Clear();
        await previous;
        if (await _setLanguage.ExecuteAsync(language) is not { } failure)
        {
            return true;
        }

        Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
        return false;
    }
}
