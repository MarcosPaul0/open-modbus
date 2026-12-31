using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Alerts;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>The modal that creates or changes one alert. Each opening has its own.</summary>
internal sealed partial class AlertEditorViewModel : ObservableObject
{
    private readonly ConnectionProfile _owner;
    private readonly AlertRule? _alert;
    private readonly SaveAlert _saveAlert;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private readonly TaskCompletionSource<bool> _closed = new();
    private Task<bool> _leaving = Task.FromResult(false);

    /// <param name="owner">The connection that the alert belongs to.</param>
    /// <param name="alert">The alert to change, or null to create one.</param>
    public AlertEditorViewModel(ConnectionProfile owner, AlertRule? alert, SaveAlert saveAlert, Questions questions, Localizer localizer)
    {
        (_owner, _alert, _saveAlert, _questions, _localizer) = (owner, alert, saveAlert, questions, localizer);
        Form = new(localizer, owner.Variables, alert);
        Message = new(localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(Title));
        };
    }

    public Texts Texts => _localizer.Texts;

    public string Title => _alert is null ? Texts.NewAlert : Texts.EditAlert;

    public AlertForm Form { get; }

    public OperationMessage Message { get; }

    /// <summary>Gives whether something was stored, when the modal closes.</summary>
    public Task<bool> Closed => _closed.Task;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand))]
    public partial bool IsSaving { get; private set; }

    public bool CanType => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanType))]
    private async Task SaveAsync()
    {
        Message.Clear();
        if (Form.Create() is not { } alert)
        {
            return;
        }

        IsSaving = true;
        try
        {
            switch (await _saveAlert.ExecuteAsync(_owner.Id, alert, isNew: _alert is null))
            {
                case SaveAlertOutcome.Saved:
                    _closed.TrySetResult(true);
                    break;
                case SaveAlertOutcome.NameInUse:
                    Form.Name.Refuse(texts => texts.AlertNameInUse);
                    break;
                case SaveAlertOutcome.Failed(var failure):
                    Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
                    break;
                default:
                    // Nothing in this window changes the alert or its variables while the modal covers them.
                    Message.ShowFailure(texts => texts.NotSaved(texts.ChangedElsewhere));
                    break;
            }
        }
        finally
        {
            IsSaving = false;
        }
    }

    // It stays enabled under the question, which covers it, so that the focus can return to it.
    [RelayCommand(CanExecute = nameof(CanType), AllowConcurrentExecutions = true)]
    private async Task CancelAsync()
    {
        if (await MayCloseAsync())
        {
            _closed.TrySetResult(false);
        }
    }

    /// <summary>The only way out without saving. It asks when something typed would be lost.</summary>
    public Task<bool> MayCloseAsync()
    {
        // The window may be closed while the modal is already on its way out, and one question is enough.
        if (_leaving.IsCompleted)
        {
            _leaving = LeaveAsync();
        }

        return _leaving;
    }

    private async Task<bool> LeaveAsync() => !Form.IsChanged || await _questions.AskAsync(new(
        _localizer,
        texts => texts.DiscardTitle,
        texts => texts.DiscardWarning,
        texts => texts.Discard,
        texts => texts.KeepEditing,
        ButtonVariant.Destructive)) == Answer.Confirm;
}
