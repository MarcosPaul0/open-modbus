using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>The modal that creates or changes one variable. Each opening has its own.</summary>
internal sealed partial class VariableEditorViewModel : ObservableObject
{
    private readonly ProfileId _owner;
    private readonly Variable? _variable;
    private readonly Workspace _workspace;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private readonly TaskCompletionSource<ConnectionProfile?> _closed = new();
    private Task<bool> _leaving = Task.FromResult(false);

    /// <param name="owner">The connection that the variable belongs to.</param>
    /// <param name="variable">The variable to change, or null to create one.</param>
    public VariableEditorViewModel(ProfileId owner, Variable? variable, Workspace workspace, Questions questions, Localizer localizer)
    {
        (_owner, _variable, _workspace, _questions, _localizer) = (owner, variable, workspace, questions, localizer);
        Form = new(localizer, variable);
        Message = new(localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(Title));
        };
    }

    public Texts Texts => _localizer.Texts;

    public string Title => _variable is null ? Texts.NewVariable : Texts.EditVariable;

    public VariableForm Form { get; }

    public OperationMessage Message { get; }

    /// <summary>Gives the connection with the stored variable when the modal closes, or null when nothing was stored.</summary>
    public Task<ConnectionProfile?> Closed => _closed.Task;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CancelCommand))]
    public partial bool IsSaving { get; private set; }

    public bool CanType => !IsSaving;

    private bool CanCancel => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanType))]
    private async Task SaveAsync()
    {
        Message.Clear();
        if (Form.Create() is not { } variable)
        {
            return;
        }

        IsSaving = true;
        try
        {
            switch (await _workspace.SaveVariableAsync(_owner, variable))
            {
                case SaveVariableOutcome.Saved(var stored):
                    _closed.TrySetResult(stored);
                    break;
                case SaveVariableOutcome.NameInUse:
                    Form.Name.Refuse(texts => texts.VariableNameInUse);
                    break;
                case SaveVariableOutcome.Failed(var failure):
                    Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
                    break;
            }
        }
        finally
        {
            IsSaving = false;
        }
    }

    // It stays enabled under the question, which covers it, so that the focus can return to it.
    [RelayCommand(CanExecute = nameof(CanCancel), AllowConcurrentExecutions = true)]
    private async Task CancelAsync()
    {
        if (await MayCloseAsync())
        {
            _closed.TrySetResult(null);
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

    private async Task<bool> LeaveAsync() =>
        !Form.IsChanged || await _questions.AskAsync(new(
            _localizer,
            texts => texts.DiscardTitle,
            texts => texts.DiscardWarning,
            texts => texts.Discard,
            texts => texts.KeepEditing,
            ButtonVariant.Destructive)) == Answer.Confirm;
}
