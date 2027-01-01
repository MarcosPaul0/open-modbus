using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Alerts;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What the modals of the alerts have in common: they save, or ask before losing what was typed.</summary>
internal abstract partial class AlertModalViewModel : ObservableObject
{
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private readonly TaskCompletionSource<bool> _closed = new();
    private Task<bool> _leaving = Task.FromResult(false);

    protected AlertModalViewModel(Questions questions, Localizer localizer)
    {
        (_questions, _localizer) = (questions, localizer);
        Message = new(localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(Title));
        };
    }

    public Texts Texts => _localizer.Texts;

    public abstract string Title { get; }

    public OperationMessage Message { get; }

    /// <summary>Gives whether something was stored, when the modal closes.</summary>
    public Task<bool> Closed => _closed.Task;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand))]
    public partial bool IsSaving { get; private set; }

    public bool CanType => !IsSaving;

    /// <summary>Whether something typed would be lost with the modal.</summary>
    protected abstract bool IsChanged { get; }

    /// <summary>Starts to store what is typed, or gives null after marking every wrong field.</summary>
    protected abstract Task<SaveAlertOutcome>? Store();

    /// <summary>Marks the field of the name, where there is one.</summary>
    protected virtual void RefuseName()
    {
    }

    [RelayCommand(CanExecute = nameof(CanType))]
    private async Task SaveAsync()
    {
        Message.Clear();
        if (Store() is not { } storing)
        {
            return;
        }

        IsSaving = true;
        try
        {
            switch (await storing)
            {
                case SaveAlertOutcome.Saved:
                    _closed.TrySetResult(true);
                    break;
                case SaveAlertOutcome.NameInUse:
                    RefuseName();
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

    private async Task<bool> LeaveAsync() => !IsChanged || await _questions.AskAsync(new(
        _localizer,
        texts => texts.DiscardTitle,
        texts => texts.DiscardWarning,
        texts => texts.Discard,
        texts => texts.KeepEditing,
        ButtonVariant.Destructive)) == Answer.Confirm;
}
