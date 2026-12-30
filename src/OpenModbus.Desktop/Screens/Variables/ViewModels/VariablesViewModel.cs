using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Reading;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Variables;

/// <summary>The variables of the open connection, with the values that the observation brings.</summary>
internal sealed partial class VariablesViewModel : ObservableObject
{
    private readonly SaveVariable _saveVariable;
    private readonly RemoveVariable _removeVariable;
    private readonly VariableObserver _observer;
    private readonly Func<ConnectionProfile, Variable?, (ModbusArea Area, ModbusAddress Address, AddressBase Base)?, VariableEditorViewModel> _createEditor;
    private readonly Questions _questions;
    private readonly TimeProvider _time;
    private readonly Localizer _localizer;
    private readonly PostedRefresh _dayRefresh;
    private ITimer? _dayWatch;
    private DateOnly _today;
    private Task _action = Task.CompletedTask;
    private ConnectionProfile? _connection;

    public VariablesViewModel(
        SaveVariable saveVariable,
        RemoveVariable removeVariable,
        VariableObserver observer,
        Func<ConnectionProfile, Variable?, (ModbusArea Area, ModbusAddress Address, AddressBase Base)?, VariableEditorViewModel> createEditor,
        Questions questions,
        OperationMessage message,
        TimeProvider time,
        Localizer localizer)
    {
        (_saveVariable, _removeVariable, _observer, _createEditor, _questions, Message, _time, _localizer) = (saveVariable, removeVariable, observer, createEditor, questions, message, time, localizer);
        _dayRefresh = new(FollowDay);
        var refresh = new PostedRefresh(ShowReadings);
        observer.Changed += (_, _) => refresh.Request();
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(PauseAllText));
            OnPropertyChanged(nameof(EmptyText));
            foreach (var row in Rows)
            {
                row.Refresh();
            }
        };
    }

    /// <summary>The user wants to look for addresses in a one-off reading.</summary>
    public event EventHandler? ReadingRequested;

    /// <summary>The variables of the connection are others now.</summary>
    public event EventHandler<ConnectionProfile>? Changed;

    public Texts Texts => _localizer.Texts;

    public OperationMessage Message { get; }

    /// <summary>How many requests read what is observed, or null while nothing is.</summary>
    public string? Summary => _observer.Summary is { } summary ? Texts.ReadSummary(summary.Variables, summary.Requests) : null;

    /// <summary>The interval of every variable that has none of its own.</summary>
    public ReadInterval Interval => (_connection?.Reading ?? ReadingOptions.Default).Interval;

    /// <summary>What a variable is for, while there is none.</summary>
    public string EmptyText => Texts.NoVariableText(Interval.Value);

    /// <summary>Every variable of the connection, by name.</summary>
    public ObservableCollection<VariableRow> Rows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasVariables))]
    public partial bool IsEmpty { get; private set; } = true;

    public bool HasVariables => !IsEmpty;

    /// <summary>The open modal, or null.</summary>
    [ObservableProperty]
    public partial VariableEditorViewModel? Editor { get; private set; }

    /// <summary>Starts over with the variables of a connection that was just opened.</summary>
    public void Open(ConnectionProfile connection)
    {
        Message.Clear();
        Rows.Clear();
        _today = LocalDay(_time.GetUtcNow());

        // A single wait until midnight would be late after the computer slept.
        _dayWatch?.Dispose();
        _dayWatch = _time.CreateTimer(_ => _dayRefresh.Request(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        List(connection);
        OnPropertyChanged(nameof(EmptyText));
    }

    /// <summary>The connection is not on screen any more.</summary>
    public void Close()
    {
        _dayWatch?.Dispose();
        _dayWatch = null;
    }

    /// <summary>A moment as the clock of the user showed it.</summary>
    public string Moment(DateTimeOffset at) => Texts.Moment(TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone), LocalDay(at) == _today);

    /// <summary>Makes these variables, and no other, stand out from the rest.</summary>
    public void Highlight(IReadOnlyList<Variable> variables)
    {
        foreach (var row in Rows)
        {
            row.IsHighlighted = variables.Any(variable => variable.Id == row.Variable.Id);
        }
    }

    /// <summary>Whether nothing is being written and no modal is open.</summary>
    public bool IsIdle => _action.IsCompleted && Editor is null;

    /// <summary>Ends when nothing is being written.</summary>
    public async Task WhenIdleAsync()
    {
        while (!_action.IsCompleted)
        {
            await _action;
        }

        await (Editor?.SaveCommand.ExecutionTask ?? Task.CompletedTask);
    }

    // It is not disabled while the modal is open, because the modal covers it and returns the focus to it.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task NewAsync() => OpenEditorAndTellAsync(null);

    /// <summary>Opens the modal of a new variable at an address that the user picked somewhere else.</summary>
    /// <returns>Whether a variable was stored.</returns>
    public Task<bool> NewAtAsync((ModbusArea Area, ModbusAddress Address, AddressBase Base) start) => OpenEditorAsync(null, start);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task EditAsync(VariableRow row) => OpenEditorAndTellAsync(row);

    [RelayCommand]
    private async Task RemoveAsync(VariableRow row)
    {
        if (Editor is not null)
        {
            return;
        }

        Message.Clear();
        var answer = await _questions.AskAsync(new(
            _localizer,
            texts => texts.RemoveTitle(row.Name),
            texts => texts.RemoveWarning,
            texts => texts.Remove,
            texts => texts.Cancel,
            ButtonVariant.Destructive));
        if (answer == Answer.Confirm)
        {
            await ChangeAsync(row, () => _removeVariable.ExecuteAsync(_connection!.Id, row.Variable.Id));
        }
    }

    /// <summary>Starts or stops observing a variable, as the user marked in its row.</summary>
    public void Observe(VariableRow row, bool isObserved)
    {
        Message.Clear();
        _ = ChangeAsync(row, () => _saveVariable.ExecuteAsync(_connection!.Id, row.Variable.WithObserved(isObserved)));
    }

    /// <summary>Stops reading a variable for now, or reads it again.</summary>
    [RelayCommand]
    private void TogglePause(VariableRow row)
    {
        if (row.IsPaused)
        {
            _observer.Resume(row.Variable.Id);
        }
        else
        {
            _observer.Pause(row.Variable.Id);
        }

        ShowReadings();
    }

    private IEnumerable<Variable> Observed => _connection?.Variables.Where(variable => variable.IsObserved) ?? [];

    private bool IsEverythingPaused => Observed.All(variable => _observer.StatusOf(variable.Id).IsPaused);

    private bool CanPauseAll => Observed.Any();

    public string PauseAllText => CanPauseAll && IsEverythingPaused ? Texts.ResumeAll : Texts.PauseAll;

    /// <summary>Pauses every observed variable or, when all of them are paused, resumes them.</summary>
    [RelayCommand(CanExecute = nameof(CanPauseAll))]
    private void TogglePauseAll()
    {
        if (IsEverythingPaused)
        {
            _observer.ResumeAll();
        }
        else
        {
            _observer.PauseAll();
        }

        ShowReadings();
    }

    [RelayCommand]
    private void GoToReading() => ReadingRequested?.Invoke(this, EventArgs.Empty);

    private async Task OpenEditorAndTellAsync(VariableRow? row)
    {
        if (await OpenEditorAsync(row, null))
        {
            Message.ShowSuccess(texts => texts.VariableSaved);
        }
    }

    private async Task<bool> OpenEditorAsync(VariableRow? row, (ModbusArea Area, ModbusAddress Address, AddressBase Base)? start)
    {
        if (Editor is not null)
        {
            return false;
        }

        Message.Clear();

        // The modal must start from what the change before it stored. Mostly there is none.
        await WhenIdleAsync();
        if (Editor is not null || (row is not null && !Rows.Contains(row)))
        {
            return false;
        }

        var editor = _createEditor(_connection!, row?.Variable, start);
        Editor = editor;
        var stored = await editor.Closed;

        // The table changes first, so that the modal knows whether what opened it is still there.
        if (stored is not null)
        {
            Apply(stored);
        }

        Editor = null;
        return stored is not null;
    }

    /// <summary>Makes one change after the other, so that each one starts from what the previous one stored.</summary>
    private Task ChangeAsync(VariableRow row, Func<Task<SaveVariableOutcome>> change)
    {
        return _action = RunAsync(_action);

        async Task RunAsync(Task previous)
        {
            await previous;

            // The previous change may have removed it, and storing it again would bring it back.
            if (!Rows.Contains(row))
            {
                return;
            }

            switch (await change())
            {
                case SaveVariableOutcome.Saved(var stored):
                    Apply(stored);
                    break;
                case SaveVariableOutcome.Failed(var failure):
                    Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
                    break;
            }

            row.Settle();
        }
    }

    /// <summary>Shows and observes what was just stored.</summary>
    private void Apply(ConnectionProfile connection)
    {
        _observer.Update(connection);
        List(connection);
    }

    /// <summary>Shows the variables by name. The row of a variable that is already there stays.</summary>
    private void List(ConnectionProfile connection)
    {
        _connection = connection;
        var rows = Rows.ToDictionary(row => row.Variable.Id);
        var ids = connection.Variables.Select(variable => variable.Id).ToHashSet();
        foreach (var gone in rows.Values.Where(row => !ids.Contains(row.Variable.Id)))
        {
            Rows.Remove(gone);
        }

        foreach (var (index, variable) in connection.Variables.Index())
        {
            if (!rows.TryGetValue(variable.Id, out var row))
            {
                row = new(variable, this);
                Rows.Insert(index, row);
            }
            else if (Rows.IndexOf(row) is var current && current != index)
            {
                Rows.Move(current, index);
            }

            row.Show(variable, _observer.StatusOf(variable.Id));
        }

        IsEmpty = Rows.Count == 0;
        ShowPause();
        Changed?.Invoke(this, connection);
    }

    private DateOnly LocalDay(DateTimeOffset at) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone).DateTime);

    /// <summary>Gives every row its date when the day of the user changes, also the ones that nothing else refreshes.</summary>
    private void FollowDay()
    {
        var today = LocalDay(_time.GetUtcNow());
        if (today == _today)
        {
            return;
        }

        _today = today;
        foreach (var row in Rows)
        {
            row.Refresh();
        }
    }

    private void ShowPause()
    {
        OnPropertyChanged(nameof(PauseAllText));
        TogglePauseAllCommand.NotifyCanExecuteChanged();
    }

    private void ShowReadings()
    {
        FollowDay();
        OnPropertyChanged(nameof(Summary));
        ShowPause();
        foreach (var row in Rows)
        {
            row.Show(row.Variable, _observer.StatusOf(row.Variable.Id));
        }
    }
}
