using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

/// <summary>The modal that creates or changes one connection. Each opening has its own.</summary>
internal sealed partial class ConnectionEditorViewModel : ObservableObject
{
    private readonly ConnectionProfile? _connection;
    private readonly Workspace _workspace;
    private readonly SaveProfile _saveProfile;
    private readonly DeviceSession _session;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private readonly TaskCompletionSource<ConnectionProfile?> _closed = new();
    private Task<bool> _leaving = Task.FromResult(false);

    /// <param name="connection">The connection to change, or null to create one.</param>
    public ConnectionEditorViewModel(ConnectionProfile? connection, Workspace workspace, SaveProfile saveProfile, DeviceSession session, ISerialPortList ports, Questions questions, Localizer localizer)
    {
        (_connection, _workspace, _saveProfile, _session, _questions, _localizer) = (connection, workspace, saveProfile, session, questions, localizer);
        Form = new(localizer, connection, ports);
        Message = new(localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(Title));
        };
    }

    public Texts Texts => _localizer.Texts;

    public string Title => _connection is null ? Texts.NewConnection : Texts.EditConnection;

    public ProfileForm Form { get; }

    public OperationMessage Message { get; }

    /// <summary>Gives the stored connection when the modal closes, or null when nothing was stored.</summary>
    public Task<ConnectionProfile?> Closed => _closed.Task;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(TestCommand), nameof(StopTestCommand))]
    public partial bool IsTesting { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(TestCommand), nameof(CancelCommand))]
    public partial bool IsSaving { get; private set; }

    public bool CanType => !IsTesting && !IsSaving;

    private bool CanSave => CanType && _workspace.CanSave;

    private bool CanCancel => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        Message.Clear();

        // All of them run, so that every wrong field is marked at once.
        var (name, settings, reading) = (Form.CreateName(), Form.CreateSettings(), Form.CreateReading());
        if (name is null || settings is null || reading is null)
        {
            return;
        }

        IsSaving = true;
        try
        {
            switch (await _saveProfile.ExecuteAsync(_connection?.Id, name, settings, reading))
            {
                case SaveOutcome.Saved(var stored):
                    _closed.TrySetResult(stored);
                    break;
                case SaveOutcome.NameInUse:
                    Form.Name.Refuse(texts => texts.NameInUse);
                    break;
                case SaveOutcome.VariableTooLarge(var variable):
                    Form.RefuseLimit(variable);
                    break;
                case SaveOutcome.Failed(var failure):
                    Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
                    break;
            }
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanType))]
    private async Task TestAsync(CancellationToken cancellationToken)
    {
        Message.Clear();
        if (Form.CreateSettings() is not { } settings)
        {
            return;
        }

        IsTesting = true;
        try
        {
            Show(await _session.TestAsync(settings, cancellationToken), settings);
        }
        finally
        {
            IsTesting = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsTesting))]
    private void StopTest() => TestCommand.Cancel();

    // It stays enabled under the question, which covers it, so that the focus can return to it.
    [RelayCommand(CanExecute = nameof(CanCancel), AllowConcurrentExecutions = true)]
    private async Task CancelAsync()
    {
        if (await MayCloseAsync())
        {
            _closed.TrySetResult(null);
        }
    }

    /// <summary>The only way out without saving. It stops a test, and asks when something typed would be lost.</summary>
    public Task<bool> MayCloseAsync()
    {
        // The window may be closed while the modal is already on its way out, and one question is enough.
        if (_leaving.IsCompleted)
        {
            _leaving = LeaveAsync();
        }

        return _leaving;
    }

    private async Task<bool> LeaveAsync()
    {
        if (IsTesting)
        {
            TestCommand.Cancel();
            await (TestCommand.ExecutionTask ?? Task.CompletedTask);
        }

        return !Form.IsChanged || await _questions.AskAsync(new(
            _localizer,
            texts => texts.DiscardTitle,
            texts => texts.DiscardWarning,
            texts => texts.Discard,
            texts => texts.KeepEditing,
            ButtonVariant.Destructive)) == Answer.Confirm;
    }

    private void Show(TestOutcome outcome, ConnectionSettings settings)
    {
        if (outcome is TestOutcome.Succeeded)
        {
            Message.ShowSuccess(texts => texts.TestSucceeded);
            return;
        }

        Message.ShowFailure(outcome switch
        {
            TestOutcome.GatewayFailed(var code) => texts => texts.TestFailed(texts.DeviceException(code)),
            TestOutcome.NoAnswer => texts => texts.TestNoAnswer(settings.Unit.Value, settings.Timeout.Value),
            TestOutcome.Failed(var failure) => texts => texts.Failure(failure, settings),
            _ => throw new UnreachableException(),
        });
    }
}
