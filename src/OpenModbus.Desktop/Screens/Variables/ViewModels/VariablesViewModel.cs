using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Reading;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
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
    private readonly AlertEngine _alerts;
    private readonly Workspace _workspace;
    private readonly Func<ConnectionProfile, Variable?, (ModbusArea Area, ModbusAddress Address, AddressBase Base)?, VariableEditorViewModel> _createEditor;
    private readonly Questions _questions;
    private readonly TimeProvider _time;
    private readonly Localizer _localizer;
    private readonly PostedRefresh _dayRefresh;
    private readonly Dictionary<VariableId, VariableRow> _all = [];
    private readonly ChangeQueue _changes = new();
    private ITimer? _dayWatch;
    private DateOnly _today;
    private ConnectionProfile? _connection;

    // By variable, because looking for them in every alert at every answer would be slow.
    private ILookup<VariableId, AlertRule> _alertsOf = Array.Empty<AlertRule>().ToLookup(_ => VariableId.New());

    public VariablesViewModel(
        SaveVariable saveVariable,
        RemoveVariable removeVariable,
        VariableObserver observer,
        AlertEngine alerts,
        Workspace workspace,
        Func<ConnectionProfile, Variable?, (ModbusArea Area, ModbusAddress Address, AddressBase Base)?, VariableEditorViewModel> createEditor,
        Questions questions,
        OperationMessage message,
        TimeProvider time,
        Localizer localizer)
    {
        (_saveVariable, _removeVariable, _observer, _alerts, _workspace, _createEditor, _questions, Message, _time, _localizer) = (saveVariable, removeVariable, observer, alerts, workspace, createEditor, questions, message, time, localizer);
        _dayRefresh = new(FollowDay);
        Filter = new(localizer);
        Filter.Changed += (_, _) => Refill();
        var refresh = new PostedRefresh(ShowReadings);
        observer.Changed += (_, _) => refresh.Request();
        alerts.Changed += (_, _) => refresh.Request();
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(LoadWarning));
            OnPropertyChanged(nameof(PauseAllText));
            OnPropertyChanged(nameof(EmptyText));
            OnPropertyChanged(nameof(ShownText));
            foreach (var row in _all.Values)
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

    /// <summary>How many requests read what is observed and how busy they keep the device, or null while nothing is.</summary>
    public string? Summary => (_observer.Summary, _observer.Load) switch
    {
        (null, _) => null,
        ({ } summary, null) => Texts.ReadSummary(summary.Variables, summary.Requests),
        ({ } summary, { } load) => $"{Texts.ReadSummary(summary.Variables, summary.Requests)} · {Texts.Load(load)}",
    };

    /// <summary>What a high load means for the readings, or null while the device keeps up.</summary>
    public string? LoadWarning => _observer.Load is { } load ? Texts.LoadWarning(load.Level) : null;

    /// <summary>The interval of every variable that has none of its own.</summary>
    public ReadInterval Interval => (_connection?.Reading ?? ReadingOptions.Default).Interval;

    /// <summary>What a variable is for, while there is none.</summary>
    public string EmptyText => Texts.NoVariableText(Interval.Value);

    public VariableListFilter Filter { get; }

    /// <summary>The variables that the filter shows, in the order that the user chose.</summary>
    public ObservableCollection<VariableRow> Rows { get; } = [];

    /// <summary>How many variables are shown, or null while all of them are.</summary>
    public string? ShownText => Rows.Count < _all.Count ? Texts.ShownOf(Rows.Count, _all.Count) : null;

    public bool HasRows => Rows.Count > 0;

    /// <summary>Whether there are variables, and the filter hides every one.</summary>
    public bool HasNoMatch => HasVariables && !HasRows;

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
        (_connection, IsEmpty) = (null, true);
        _all.Clear();
        Filter.Reset();
        _today = LocalDay(_time.GetUtcNow());

        // A single wait until midnight would be late after the computer slept.
        _dayWatch?.Dispose();
        _dayWatch = _time.CreateTimer(_ => _dayRefresh.Request(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        Show(connection);
        Changed?.Invoke(this, connection);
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
        if (variables.Any(variable => _all.TryGetValue(variable.Id, out var row) && !Rows.Contains(row)))
        {
            Filter.Clear();
        }

        foreach (var row in _all.Values)
        {
            row.IsHighlighted = variables.Any(variable => variable.Id == row.Variable.Id);
        }
    }

    /// <summary>Whether nothing is being written and no modal is open.</summary>
    public bool IsIdle => _changes.IsIdle && Editor is null;

    /// <summary>Ends when nothing is being written.</summary>
    public async Task WhenIdleAsync()
    {
        await _changes.WhenIdleAsync();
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
        var alerts = _workspace.Profiles.Single(profile => profile.Id == _connection!.Id).AlertsOn(row.Variable.Id).Count;
        var answer = await _questions.AskAsync(new(
            _localizer,
            texts => texts.RemoveTitle(row.Name),
            texts => texts.RemoveVariableWarning(alerts),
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
    private void ClearFilter() => Filter.Clear();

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
        if (Editor is not null || (row is not null && !Exists(row)))
        {
            return false;
        }

        var editor = _createEditor(_connection!, row?.Variable, start);
        Editor = editor;
        var stored = await editor.Closed;

        // The table changes first, so that the modal knows whether what opened it is still there.
        if (stored is not null)
        {
            Apply();
        }

        Editor = null;
        return stored is not null;
    }

    /// <summary>Makes one change after the other, so that each one starts from what the previous one stored.</summary>
    private Task ChangeAsync(VariableRow row, Func<Task<SaveVariableOutcome>> change) => _changes.RunAsync(async () =>
    {
        // The previous change may have removed it, and storing it again would bring it back.
        if (!Exists(row))
        {
            return;
        }

        switch (await change())
        {
            case SaveVariableOutcome.Saved:
                Apply();
                break;
            case SaveVariableOutcome.Failed(var failure):
                Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
                break;
        }

        row.Settle();
    });

    /// <summary>Shows and observes what is stored now, which may be more than the last change.</summary>
    private void Apply()
    {
        var stored = _workspace.Profiles.Single(profile => profile.Id == _connection!.Id);
        _alerts.Update(stored);
        Show(stored);
        Changed?.Invoke(this, stored);
    }

    /// <summary>Takes the variables of the connection. The row of a variable that is already there stays.</summary>
    public void Show(ConnectionProfile connection)
    {
        _connection = connection;
        _alertsOf = connection.Alerts.SelectMany(alert => alert.Variables, (alert, id) => (Alert: alert, Variable: id)).ToLookup(pair => pair.Variable, pair => pair.Alert);
        var ids = connection.Variables.Select(variable => variable.Id).ToHashSet();
        foreach (var gone in _all.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            _all.Remove(gone);
        }

        foreach (var variable in connection.Variables)
        {
            if (!_all.TryGetValue(variable.Id, out var row))
            {
                _all.Add(variable.Id, row = new(variable, this));
            }

            row.Show(variable, _observer.StatusOf(variable.Id), AlertsOf(variable.Id));
        }

        IsEmpty = _all.Count == 0;
        Arrange();
        ShowPause();
    }

    /// <summary>Shows what the filter asks for. A row that was on screen and still is does not lose the focus.</summary>
    private void Arrange()
    {
        var shown = VariableSelection.Select(_connection?.Variables ?? [], id => _all[id].Status, Filter.Value).Select(variable => _all[variable.Id]).ToList();
        if (!shown.SequenceEqual(Rows))
        {
            var kept = shown.ToHashSet();
            for (var index = Rows.Count - 1; index >= 0; index--)
            {
                if (!kept.Contains(Rows[index]))
                {
                    Rows.RemoveAt(index);
                }
            }

            foreach (var (index, row) in shown.Index())
            {
                if (index < Rows.Count && Rows[index] == row)
                {
                    continue;
                }

                if (Rows.IndexOf(row) is var current and >= 0)
                {
                    Rows.Move(current, index);
                }
                else
                {
                    Rows.Insert(index, row);
                }
            }
        }

        ShowCount();
    }

    // Moving hundreds of rows one by one is slower than showing them again, and here the focus is not in a row.
    private void Refill()
    {
        Rows.Clear();
        Arrange();
    }

    private void ShowCount()
    {
        OnPropertyChanged(nameof(ShownText));
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(HasNoMatch));
    }

    private VariableAlerts AlertsOf(VariableId id)
    {
        var alerts = _alertsOf[id].ToList();
        if (alerts.Count == 0)
        {
            return VariableAlerts.None;
        }

        var active = alerts.Where(alert => _alerts.StateOf(alert.Id) == AlertState.Active).ToList();
        var bell = active.Count > 0 ? BellState.Active : alerts.Exists(alert => alert.IsEnabled) ? BellState.Normal : BellState.Dimmed;
        return new(bell, Names(alerts), Names(active));

        static string Names(IEnumerable<AlertRule> alerts) => string.Join(", ", alerts.Select(alert => alert.Name.Value));
    }

    private bool Exists(VariableRow row) => _all.ContainsKey(row.Variable.Id);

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
        foreach (var row in _all.Values)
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
        OnPropertyChanged(nameof(LoadWarning));
        ShowPause();
        foreach (var row in _all.Values)
        {
            row.Show(row.Variable, _observer.StatusOf(row.Variable.Id), AlertsOf(row.Variable.Id));
        }

        if (Filter.FollowsState)
        {
            Arrange();
        }
    }
}
