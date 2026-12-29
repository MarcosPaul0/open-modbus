using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>The saved connections and what the user does with them.</summary>
internal sealed partial class ConnectionsViewModel : ObservableObject
{
    private readonly Workspace _workspace;
    private readonly DeviceSession _session;
    private readonly Func<ConnectionProfile?, ConnectionEditorViewModel> _createEditor;
    private readonly IFilePicker _files;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private Task _action = Task.CompletedTask;
    private bool _isListChanging;

    public ConnectionsViewModel(
        Workspace workspace,
        DeviceSession session,
        Func<ConnectionProfile?, ConnectionEditorViewModel> createEditor,
        IFilePicker files,
        Questions questions,
        OperationMessage message,
        Localizer localizer)
    {
        (_workspace, _session, _createEditor, _files, _questions, Message, _localizer) = (workspace, session, createEditor, files, questions, message, localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(StartupNotice));
        };
    }

    /// <summary>The session is connected to this connection.</summary>
    public event EventHandler<ConnectionProfile>? Connected;

    public Texts Texts => _localizer.Texts;

    public OperationMessage Message { get; }

    public IReadOnlyList<ConnectionProfile> Connections => _workspace.Profiles;

    public ConnectionProfile? Selected
    {
        get => _isListChanging ? null : _workspace.Selected;
        set
        {
            // The selector gives null for a moment when its list changes.
            if (value is not null && value != _workspace.Selected)
            {
                _ = SelectAsync(value);
            }
        }
    }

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

    /// <summary>The open modal, or null.</summary>
    [ObservableProperty]
    public partial ConnectionEditorViewModel? Editor { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelConnectCommand))]
    public partial bool IsConnecting { get; private set; }

    /// <summary>Whether a write, a question or a file picker is open.</summary>
    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    public bool CanAct => !IsBusy && !IsConnecting;

    private bool CanChange => CanAct && _workspace.CanSave;

    private bool CanExportAll => CanAct && Connections.Count > 0;

    private bool CanUse(ConnectionProfile? connection) => CanAct && connection is not null;

    [RelayCommand(CanExecute = nameof(CanUse))]
    private async Task ConnectAsync(ConnectionProfile connection, CancellationToken cancellationToken)
    {
        Message.Clear();
        IsConnecting = true;
        ConnectionFailure? failure;
        try
        {
            failure = await _session.ConnectAsync(connection.Settings, cancellationToken);
        }
        finally
        {
            IsConnecting = false;
        }

        switch (failure)
        {
            case null:
                Connected?.Invoke(this, connection);
                break;
            case ConnectionFailure.Cancelled:
                Message.ShowFailure(texts => texts.Cancelled);
                break;
            case { } reason:
                Message.ShowFailure(texts => texts.NotConnected(connection.Name.Value, texts.Failure(reason, connection.Settings.Timeout.Value)));
                break;
        }
    }

    [RelayCommand(CanExecute = nameof(IsConnecting))]
    private void CancelConnect() => ConnectCommand.Cancel();

    // Neither is disabled while the modal is open, because it covers them and returns the focus to them.
    [RelayCommand(CanExecute = nameof(CanAct), AllowConcurrentExecutions = true)]
    private Task NewAsync() => OpenEditorAsync(null);

    [RelayCommand(CanExecute = nameof(CanUse), AllowConcurrentExecutions = true)]
    private Task EditAsync(ConnectionProfile connection) => OpenEditorAsync(connection);

    [RelayCommand(CanExecute = nameof(CanUse))]
    private async Task DuplicateAsync(ConnectionProfile connection) => await RunAsync(async () =>
    {
        switch (await _workspace.DuplicateAsync(connection, Texts.CopyMarker))
        {
            case SaveOutcome.Saved:
                Message.ShowSuccess(texts => texts.ConnectionSaved);
                break;
            case SaveOutcome.NameInUse:
                Report(StorageFailure.NameInUse);
                break;
            case SaveOutcome.Failed(var failure):
                Report(failure);
                break;
        }
    });

    [RelayCommand(CanExecute = nameof(CanUse))]
    private async Task RemoveAsync(ConnectionProfile connection) => await RunAsync(async () =>
    {
        var answer = await _questions.AskAsync(new(
            _localizer,
            texts => texts.RemoveTitle(connection.Name.Value),
            texts => texts.RemoveWarning,
            texts => texts.Remove,
            texts => texts.Cancel,
            ButtonVariant.Destructive));
        if (answer == Answer.Confirm && await _workspace.RemoveAsync(connection) is { } failure)
        {
            Report(failure);
        }
    });

    [RelayCommand(CanExecute = nameof(CanUse))]
    private async Task ExportAsync(ConnectionProfile connection) =>
        await RunAsync(() => ExportAsync(connection, Texts.Export, $"{FileNameOf(connection.Name)}.json"));

    [RelayCommand(CanExecute = nameof(CanExportAll))]
    private async Task ExportAllAsync() => await RunAsync(() => ExportAsync(null, Texts.ExportAll, "openmodbus.json"));

    [RelayCommand(CanExecute = nameof(CanChange))]
    private async Task ImportAsync() => await RunAsync(async () =>
    {
        string? path;
        try
        {
            path = await _files.PickOpenAsync(Texts.Import);
        }
        catch (FilePickerUnavailableException)
        {
            Message.ShowFailure(texts => texts.NotImported(texts.NoFilePicker));
            return;
        }

        if (path is null)
        {
            return;
        }

        switch (await _workspace.ImportAsync(path, CancellationToken.None))
        {
            case ImportOutcome.Imported(var count):
                Message.ShowSuccess(texts => texts.ProfilesImported(count));
                break;
            case ImportOutcome.Refused(var reason):
                Message.ShowFailure(texts => texts.NotImported(texts.ProfileFile(reason)));
                break;
            case ImportOutcome.Failed(var failure):
                Message.ShowFailure(texts => texts.NotImported(texts.StorageFailure(failure)));
                break;
        }
    });

    private async Task ExportAsync(ConnectionProfile? connection, string title, string suggestedName)
    {
        string? path;
        try
        {
            path = await _files.PickSaveAsync(title, suggestedName);
        }
        catch (FilePickerUnavailableException)
        {
            Message.ShowFailure(texts => texts.NotExported(texts.NoFilePicker));
            return;
        }

        if (path is null)
        {
            return;
        }

        var count = connection is null ? Connections.Count : 1;
        if (await _workspace.ExportAsync(path, connection, CancellationToken.None) is { } failure)
        {
            Message.ShowFailure(texts => texts.NotExported(texts.StorageFailure(failure)));
            return;
        }

        Message.ShowSuccess(texts => texts.ProfilesExported(count));
    }

    /// <summary>The name without what some system refuses in a file, whichever system this one is.</summary>
    private static string FileNameOf(ProfileName name) =>
        string.Concat(name.Value.Select(letter => char.IsControl(letter) || "<>:\"/\\|?*".Contains(letter) ? '_' : letter));

    /// <summary>Ends when nothing is being written, in the list or in the modal.</summary>
    public async Task WhenIdleAsync()
    {
        await _action;
        await (Editor?.SaveCommand.ExecutionTask ?? Task.CompletedTask);
    }

    private async Task OpenEditorAsync(ConnectionProfile? connection)
    {
        Message.Clear();
        var editor = _createEditor(connection);
        Editor = editor;
        var stored = await editor.Closed;

        // The list changes first, so that the modal knows whether what opened it is still there.
        Refresh();
        Editor = null;
        if (stored is not null)
        {
            Message.ShowSuccess(texts => texts.ConnectionSaved);
        }
    }

    private async Task SelectAsync(ConnectionProfile connection) => await RunAsync(async () =>
    {
        if (await _workspace.SelectAsync(connection) is { } failure)
        {
            Report(failure);
        }
    });

    private void Report(StorageFailure failure) => Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));

    private async Task RunAsync(Func<Task> action)
    {
        Message.Clear();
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
            Refresh();
            done.SetResult();
        }
    }

    private void Refresh()
    {
        // The selector loses an item that leaves its list, and ignores the next one unless it was told so before.
        _isListChanging = true;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(Connections));
        _isListChanging = false;
        OnPropertyChanged(nameof(Selected));
        RefreshCommands();
    }

    partial void OnIsBusyChanged(bool value) => RefreshCommands();

    partial void OnIsConnectingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanAct));
        RefreshCommands();
    }

    private void RefreshCommands()
    {
        foreach (var command in new IRelayCommand[] { ConnectCommand, NewCommand, EditCommand, DuplicateCommand, RemoveCommand, ExportCommand, ExportAllCommand, ImportCommand })
        {
            command.NotifyCanExecuteChanged();
        }
    }
}
