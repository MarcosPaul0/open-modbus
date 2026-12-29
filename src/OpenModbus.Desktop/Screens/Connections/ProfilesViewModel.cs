using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>The saved profiles and what the user does with them.</summary>
internal sealed partial class ProfilesViewModel : ObservableObject
{
    private readonly Workspace _workspace;
    private readonly IFilePicker _files;
    private readonly OperationMessage _message;
    private readonly Localizer _localizer;
    private bool _isListChanging;
    private Task _action = Task.CompletedTask;
    private Task _selection = Task.CompletedTask;

    public ProfilesViewModel(Workspace workspace, ProfileForm form, IFilePicker files, OperationMessage message, Localizer localizer)
    {
        (_workspace, Form, _files, _message, _localizer) = (workspace, form, files, message, localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(NothingSelected));
            OnPropertyChanged(nameof(StartupNotice));
        };
        form.Load(workspace.Selected);
    }

    /// <summary>The form now holds another profile, so what came from the previous one must go.</summary>
    public event EventHandler? Opened;

    public Texts Texts => _localizer.Texts;

    public ProfileForm Form { get; }

    public IReadOnlyList<ConnectionProfile> Profiles => _workspace.Profiles;

    public ConnectionProfile? Selected
    {
        get => _isListChanging ? null : Form.Profile;
        set
        {
            // The selector gives null for a moment when its list changes.
            if (value is not null && value.Id != Form.Profile?.Id && !IsBusy)
            {
                _ = OpenAsync(value);
            }
        }
    }

    /// <summary>What the selector says while the form holds a new profile.</summary>
    public string NothingSelected => Profiles.Count == 0 ? Texts.NoProfileSaved : Texts.NewProfile;

    /// <summary>
    /// What went wrong with the stored configuration when the application opened. It stays on screen,
    /// because it says why nothing can be saved or where the old profiles are.
    /// </summary>
    public string? StartupNotice => _workspace.Startup switch
    {
        LoadOutcome.Replaced(var copy) => Texts.ConfigurationDamaged(copy),
        LoadOutcome.Blocked(var failure) => Texts.ConfigurationBlocked(Texts.StorageFailure(failure)),
        _ => null,
    };

    /// <summary>Whether a test or a read is running. The profiles must not change under it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelect))]
    public partial bool IsDeviceBusy { get; set; }

    /// <summary>Whether an action on the profiles is running.</summary>
    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    /// <summary>The open question, or null.</summary>
    [ObservableProperty]
    public partial Question? Question { get; private set; }

    /// <summary>Whether the window may close at once, with nothing to ask and nothing to wait for.</summary>
    public bool CanClose => !IsBusy && !Form.IsChanged && _selection.IsCompleted;

    /// <summary>The selector stays enabled during an action, because a control that is disabled loses the focus.</summary>
    public bool CanSelect => !IsDeviceBusy;

    public bool CanAct => !IsDeviceBusy && !IsBusy;

    /// <summary>Whether the form holds a stored profile, which can be copied or removed.</summary>
    public bool CanActOnStored => CanAct && Form.Profile is not null;

    public bool CanExportAll => CanAct && Profiles.Count > 0;

    /// <summary>Whether something new can be stored.</summary>
    public bool CanSave => CanAct && _workspace.CanSave;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await RunAsync(StoreAsync);

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task NewAsync() => await OpenAsync(null);

    [RelayCommand(CanExecute = nameof(CanActOnStored))]
    private async Task DuplicateAsync() => await RunAsync(async () =>
    {
        if (!await MayLeaveAsync())
        {
            return;
        }

        switch (await _workspace.DuplicateAsync(Form.Profile!, Texts.CopyMarker))
        {
            case SaveOutcome.Saved(var copy):
                Show(copy);
                _message.ShowSuccess(texts => texts.ProfileSaved);
                break;
            case SaveOutcome.NameInUse:
                Report(StorageFailure.NameInUse);
                break;
            case SaveOutcome.Failed(var failure):
                Report(failure);
                break;
        }
    });

    [RelayCommand(CanExecute = nameof(CanActOnStored))]
    private async Task RemoveAsync() => await RunAsync(async () =>
    {
        var profile = Form.Profile!;
        var answer = await AskAsync(new(
            _localizer,
            texts => texts.RemoveTitle(profile.Name.Value),
            texts => texts.RemoveWarning,
            texts => texts.Remove,
            canDiscard: false,
            ButtonVariant.Destructive));
        if (answer != Answer.Confirm)
        {
            return;
        }

        if (await _workspace.RemoveAsync(profile) is { } failure)
        {
            Report(failure);
        }
        else
        {
            Show(_workspace.Selected);
        }
    });

    [RelayCommand(CanExecute = nameof(CanActOnStored))]
    private async Task ExportAsync() => await RunAsync(() => ExportAsync(onlySelected: true));

    [RelayCommand(CanExecute = nameof(CanExportAll))]
    private async Task ExportAllAsync() => await RunAsync(() => ExportAsync(onlySelected: false));

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task ImportAsync() => await RunAsync(async () =>
    {
        _message.Clear();
        string? path;
        try
        {
            path = await _files.PickOpenAsync(Texts.Import);
        }
        catch (FilePickerUnavailableException)
        {
            _message.ShowFailure(texts => texts.NotImported(texts.NoFilePicker));
            return;
        }

        if (path is null)
        {
            return;
        }

        switch (await _workspace.ImportAsync(path, CancellationToken.None))
        {
            case ImportOutcome.Imported(var count):
                _message.ShowSuccess(texts => texts.ProfilesImported(count));
                break;
            case ImportOutcome.Refused(var reason):
                _message.ShowFailure(texts => texts.NotImported(texts.ProfileFile(reason)));
                break;
            case ImportOutcome.Failed(var failure):
                _message.ShowFailure(texts => texts.NotImported(texts.StorageFailure(failure)));
                break;
        }
    });

    private async Task ExportAsync(bool onlySelected)
    {
        _message.Clear();
        if (!await MayLeaveAsync())
        {
            return;
        }

        // Changes that the user gave up stay on the form until the file exists, in case nothing is exported.
        var typed = Form.Typed();
        var profile = onlySelected ? Form.Profile : null;
        string? path;
        try
        {
            path = await _files.PickSaveAsync(
                onlySelected ? Texts.ExportProfile : Texts.ExportAll,
                profile is null ? "openmodbus.json" : $"{FileNameOf(profile.Name)}.json");
        }
        catch (FilePickerUnavailableException)
        {
            _message.ShowFailure(texts => texts.NotExported(texts.NoFilePicker));
            return;
        }

        if (path is null)
        {
            return;
        }

        var count = profile is null ? Profiles.Count : 1;
        if (await _workspace.ExportAsync(path, profile, CancellationToken.None) is { } failure)
        {
            _message.ShowFailure(texts => texts.NotExported(texts.StorageFailure(failure)));
            return;
        }

        if (Form.Typed().SequenceEqual(typed))
        {
            Form.Load(Form.Profile);
        }

        _message.ShowSuccess(texts => texts.ProfilesExported(count));
    }

    /// <summary>The name without what some system refuses in a file, whichever system this one is.</summary>
    private static string FileNameOf(ProfileName name) =>
        string.Concat(name.Value.Select(letter => char.IsControl(letter) || "<>:\"/\\|?*".Contains(letter) ? '_' : letter));

    /// <summary>Waits for what is running and asks about what was not saved.</summary>
    /// <returns>Whether the window may close now.</returns>
    public async Task<bool> PrepareToCloseAsync()
    {
        if (Question is not null)
        {
            return false;
        }

        await WhenIdleAsync();
        var mayClose = false;
        await RunAsync(async () => mayClose = await MayLeaveAsync());
        return mayClose;
    }

    private async Task OpenAsync(ConnectionProfile? profile)
    {
        var mayLeave = true;

        // The selector stays enabled and keeps the focus when there is nothing to ask.
        if (Form.IsChanged)
        {
            await RunAsync(async () => mayLeave = await MayLeaveAsync());
        }

        if (!mayLeave)
        {
            return;
        }

        Show(profile);
        if (profile is not null)
        {
            await (_selection = RememberAsync(profile));
        }
    }

    private async Task RememberAsync(ConnectionProfile profile)
    {
        if (await _workspace.SelectAsync(profile) is { } failure)
        {
            Report(failure);
        }
    }

    private void Report(StorageFailure failure) => _message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));

    private void Show(ConnectionProfile? profile)
    {
        Form.Load(profile);
        Refresh();
        Opened?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The only way out of a form with changes: they are saved, or the user gives them up.</summary>
    private async Task<bool> MayLeaveAsync()
    {
        if (!Form.IsChanged)
        {
            return true;
        }

        var name = Form.Profile?.Name.Value;
        return await AskAsync(new(
            _localizer,
            texts => texts.SaveChangesTitle,
            texts => name is null ? texts.NewProfileNotSaved : texts.ChangesNotSaved(name),
            texts => texts.Save,
            canDiscard: true)) switch
        {
            Answer.Confirm => await StoreAsync(),
            Answer.Discard => true,
            _ => false,
        };
    }

    private async Task<Answer> AskAsync(Question question)
    {
        Question = question;
        try
        {
            return await question.Answered;
        }
        finally
        {
            Question = null;
        }
    }

    /// <returns>Whether the form is stored now. The reason is on screen when it is not.</returns>
    private async Task<bool> StoreAsync()
    {
        _message.Clear();

        // Both run, so that every wrong field is marked at once.
        var (name, settings) = (Form.CreateName(), Form.CreateSettings());
        if (name is null || settings is null)
        {
            return false;
        }

        var typed = Form.Typed();
        switch (await _workspace.SaveAsync(Form.Profile?.Id, name, settings))
        {
            case SaveOutcome.Saved(var profile):
                Form.Accept(profile, typed);
                _message.ShowSuccess(texts => texts.ProfileSaved);
                return true;
            case SaveOutcome.NameInUse:
                Form.Name.Refuse(texts => texts.NameInUse);
                return false;
            case SaveOutcome.Failed(var failure):
                Report(failure);
                return false;
            default:
                throw new UnreachableException();
        }
    }

    /// <summary>Ends when no action runs and the last selection, for which the user does not wait, is stored.</summary>
    public async Task WhenIdleAsync()
    {
        await _action;
        await _selection;
    }

    private async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        var done = new TaskCompletionSource();
        _action = done.Task;
        try
        {
            await action();
        }
        finally
        {
            IsBusy = false;

            // The selector may show a choice that was not followed.
            Refresh();
            done.SetResult();
        }
    }

    private void Refresh()
    {
        // The selector loses an item that leaves its list, and ignores the next one unless it was told so before.
        _isListChanging = true;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(Profiles));
        _isListChanging = false;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(NothingSelected));
        RefreshCommands();
    }

    partial void OnIsBusyChanged(bool value) => RefreshCommands();

    partial void OnIsDeviceBusyChanged(bool value) => RefreshCommands();

    private void RefreshCommands()
    {
        foreach (var command in new IRelayCommand[] { SaveCommand, NewCommand, DuplicateCommand, RemoveCommand, ExportCommand, ExportAllCommand, ImportCommand })
        {
            command.NotifyCanExecuteChanged();
        }
    }
}
