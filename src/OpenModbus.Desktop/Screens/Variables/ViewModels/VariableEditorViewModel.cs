using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>The modal that creates or changes one variable. Each opening has its own.</summary>
internal sealed partial class VariableEditorViewModel : ObservableObject
{
    private readonly ConnectionProfile _owner;
    private readonly Variable? _variable;
    private readonly SaveVariable _saveVariable;
    private readonly DeviceSession _session;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private readonly TaskCompletionSource<ConnectionProfile?> _closed = new();
    private readonly PostedRefresh _refresh;
    private Task<bool> _leaving = Task.FromResult(false);
    private IReadOnlyList<ushort>? _read;
    private object? _asked;

    /// <param name="owner">The connection that the variable belongs to.</param>
    /// <param name="variable">The variable to change, or null to create one.</param>
    /// <param name="start">Where a new variable starts, or null for the first address.</param>
    public VariableEditorViewModel(ConnectionProfile owner, Variable? variable, (ModbusArea Area, ModbusAddress Address, AddressBase Base)? start, SaveVariable saveVariable, DeviceSession session, Questions questions, Localizer localizer)
    {
        (_owner, _variable, _saveVariable, _session, _questions, _localizer) = (owner, variable, saveVariable, session, questions, localizer);
        Form = new(localizer, owner.Reading, variable, start);
        Message = new(localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(Title));
            ShowResults();
        };
        Form.Changed += (_, _) => ShowResults();
        _refresh = new(() => IsConnected = session.IsConnected);
        IsConnected = session.IsConnected;
        session.ConnectionChanged += OnConnectionChanged;
        _ = ForgetSessionAsync();
    }

    public Texts Texts => _localizer.Texts;

    public string Title => _variable is null ? Texts.NewVariable : Texts.EditVariable;

    public VariableForm Form { get; }

    public OperationMessage Message { get; }

    /// <summary>Gives the connection with the stored variable when the modal closes, or null when nothing was stored.</summary>
    public Task<ConnectionProfile?> Closed => _closed.Task;

    /// <summary>What the last test read, as the list would show it. Null while there is none, or while a field is wrong.</summary>
    [ObservableProperty]
    public partial string? Result { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDisconnected))]
    [NotifyCanExecuteChangedFor(nameof(TestCommand))]
    public partial bool IsConnected { get; private set; }

    /// <summary>Whether nothing can be tested now.</summary>
    public bool IsDisconnected => !IsConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(TestCommand), nameof(StopTestCommand))]
    public partial bool IsTesting { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(TestCommand), nameof(CancelCommand))]
    public partial bool IsSaving { get; private set; }

    public bool CanType => !IsSaving && !IsTesting;

    private bool CanTest => CanType && IsConnected;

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
            switch (await _saveVariable.ExecuteAsync(_owner.Id, variable))
            {
                case SaveVariableOutcome.Saved(var stored):
                    _closed.TrySetResult(stored);
                    break;
                case SaveVariableOutcome.NameInUse:
                    Form.Name.Refuse(texts => texts.VariableNameInUse);
                    break;
                case SaveVariableOutcome.AlreadyExists(var existing):
                    Form.Address.Refuse(texts => texts.VariableExists(existing.Name.Value));
                    break;
                case SaveVariableOutcome.LargerThanLimit:
                    Form.RefuseSize(variable.Range.Quantity);
                    break;
                case SaveVariableOutcome.UsedByAlerts(var alerts):
                    if (!Form.RefuseKind(alerts))
                    {
                        Message.ShowFailure(texts => texts.UsedByAlerts(alerts));
                    }

                    break;
                case SaveVariableOutcome.Failed(var failure):
                    // The reason takes the place of the result of the test.
                    _read = null;
                    ShowResults();
                    Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
                    break;
            }
        }
        finally
        {
            IsSaving = false;
        }
    }

    /// <summary>Reads what is typed once, over the open connection, and stores nothing.</summary>
    [RelayCommand(CanExecute = nameof(CanTest))]
    private async Task TestAsync(CancellationToken cancellationToken)
    {
        Message.Clear();
        _read = null;
        ShowResults();
        if (Form.CreateRange() is not { } range)
        {
            return;
        }

        IsTesting = true;
        try
        {
            switch (await _session.ReadIfOpenAsync(range, cancellationToken))
            {
                case ReadOutcome.Values(var values):
                    (_read, _asked) = (values, Form.Asked);
                    ShowResults();
                    break;
                case ReadOutcome.DeviceException(var code):
                    Message.ShowFailure(texts => texts.DeviceException(code));
                    break;
                case ReadOutcome.Failed(var failure):
                    Message.ShowFailure(texts => texts.Failure(failure, _owner.Settings));
                    break;
                case null when _session.Drop is { } drop:
                    // The connection dropped with the request of an observed variable, while the test waited for its turn.
                    Message.ShowFailure(texts => texts.Failure(drop, _owner.Settings));
                    break;
            }
        }
        finally
        {
            IsTesting = false;
            IsConnected = _session.IsConnected;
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

    /// <summary>Works out the results from what was read and what is typed now, without another request.</summary>
    private void ShowResults()
    {
        if (_read is not null && !Equals(_asked, Form.Asked))
        {
            _read = null;
        }

        var typed = _read is null ? null : Form.CreateInterpretation(marks: false);
        Result = Show(typed, withUnit: true);
        foreach (var option in Form.Orders)
        {
            option.Result = typed is Interpretation.Number { Quantity: > 1 } ? Show(Form.CreateInterpretation(marks: false, option.Order), withUnit: false) : null;
        }
    }

    private string? Show(Interpretation? interpretation, bool withUnit)
    {
        if (_read is null || interpretation is null)
        {
            return null;
        }

        var display = (interpretation as Interpretation.Number)?.Display;
        var value = ValueFormat.Show(interpretation.Decode(_read), display, Texts.Numbers);
        return withUnit && display is { Unit.Length: > 0 } ? $"{value} {display.Unit}" : value;
    }

    private void OnConnectionChanged(object? sender, EventArgs e) => _refresh.Request();

    /// <summary>The session outlives the modal, and would keep it alive.</summary>
    private async Task ForgetSessionAsync()
    {
        await Closed;
        _session.ConnectionChanged -= OnConnectionChanged;
    }
}
