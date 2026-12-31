using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>The alerts of the open connection, beside what triggered in this session.</summary>
internal sealed partial class AlertsViewModel : ObservableObject
{
    private readonly RemoveAlert _removeAlert;
    private readonly AlertEngine _engine;
    private readonly Workspace _workspace;
    private readonly Func<ConnectionProfile, AlertRule?, AlertEditorViewModel> _createEditor;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private readonly ChangeQueue _changes = new();
    private ConnectionProfile? _connection;

    public AlertsViewModel(
        RemoveAlert removeAlert,
        AlertEngine engine,
        Workspace workspace,
        Func<ConnectionProfile, AlertRule?, AlertEditorViewModel> createEditor,
        SessionViewModel session,
        Questions questions,
        OperationMessage message,
        Localizer localizer)
    {
        (_removeAlert, _engine, _workspace, _createEditor, Session, _questions, Message, _localizer) = (removeAlert, engine, workspace, createEditor, session, questions, message, localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            foreach (var row in Rows)
            {
                row.Refresh();
            }
        };
    }

    /// <summary>The alerts of the connection are others now.</summary>
    public event EventHandler<ConnectionProfile>? Changed;

    public Texts Texts => _localizer.Texts;

    public OperationMessage Message { get; }

    /// <summary>What triggered, also over other connections.</summary>
    public SessionViewModel Session { get; }

    /// <summary>By name.</summary>
    public ObservableCollection<AlertRow> Rows { get; } = [];

    public bool HasRows => Rows.Count > 0;

    public bool IsEmpty => !HasRows;

    /// <summary>The open modal, or null.</summary>
    [ObservableProperty]
    public partial AlertEditorViewModel? Editor { get; private set; }

    /// <summary>Starts over with the alerts of a connection that was just opened.</summary>
    public void Open(ConnectionProfile connection)
    {
        Message.Clear();
        Rows.Clear();
        Show(connection);
    }

    /// <summary>Takes the alerts of the connection. The row of one that is already there stays.</summary>
    public void Show(ConnectionProfile connection)
    {
        _connection = connection;
        var rows = Rows.ToDictionary(row => row.Alert.Id);
        foreach (var gone in Rows.Where(row => !connection.Alerts.Any(alert => alert.Id == row.Alert.Id)).ToList())
        {
            Rows.Remove(gone);
        }

        foreach (var (index, alert) in connection.Alerts.Index())
        {
            if (!rows.TryGetValue(alert.Id, out var row))
            {
                Rows.Insert(index, new(alert, connection.Variables, this));
                continue;
            }

            if (Rows.IndexOf(row) is var current && current != index)
            {
                Rows.Move(current, index);
            }

            row.Show(alert, connection.Variables);
        }

        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(IsEmpty));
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
    private Task NewAsync() => OpenEditorAsync(null);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task EditAsync(AlertRow row) => OpenEditorAsync(row);

    [RelayCommand]
    private async Task RemoveAsync(AlertRow row)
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
            await ChangeAsync(row, () => _removeAlert.ExecuteAsync(_connection!.Id, row.Alert.Id));
        }
    }

    private async Task OpenEditorAsync(AlertRow? row)
    {
        if (Editor is not null)
        {
            return;
        }

        Message.Clear();

        // The modal must start from what the change before it stored. Mostly there is none.
        await WhenIdleAsync();
        if (Editor is not null || (row is not null && !Rows.Contains(row)))
        {
            return;
        }

        var editor = _createEditor(_connection!, row?.Alert);
        Editor = editor;
        var isStored = await editor.Closed;

        // The list changes first, so that the modal knows whether what opened it is still there.
        if (isStored)
        {
            Apply();
            Message.ShowSuccess(texts => texts.AlertSaved);
        }

        Editor = null;
    }

    /// <summary>Makes one change after the other. One about an alert that is gone by then does nothing.</summary>
    private Task ChangeAsync(AlertRow row, Func<Task<SaveAlertOutcome>> change) => _changes.RunAsync(async () =>
    {
        if (!Rows.Contains(row))
        {
            return;
        }

        switch (await change())
        {
            case SaveAlertOutcome.Saved:
                Apply();
                break;
            case SaveAlertOutcome.Failed(var failure):
                Message.ShowFailure(texts => texts.NotSaved(texts.StorageFailure(failure)));
                break;
        }
    });

    /// <summary>Shows and evaluates what is stored now, which may be more than the last change.</summary>
    private void Apply()
    {
        var stored = _workspace.Profiles.Single(profile => profile.Id == _connection!.Id);
        _engine.Update(stored);
        Show(stored);
        Changed?.Invoke(this, stored);
    }
}
