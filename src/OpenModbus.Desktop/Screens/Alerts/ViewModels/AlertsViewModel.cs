using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Notifications;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>The alerts of the open connection, beside what triggered in this session.</summary>
internal sealed partial class AlertsViewModel : ObservableObject
{
    private static readonly TimeSpan _longestWait = TimeSpan.FromDays(1);
    private readonly AlertChanges _alertChanges;
    private readonly AlertEngine _engine;
    private readonly Workspace _workspace;
    private readonly Func<ConnectionProfile, AlertRule?, AlertEditorViewModel> _createEditor;
    private readonly Func<ConnectionProfile, CommunicationEditorViewModel> _createCommunicationEditor;
    private readonly NotificationSender _notifications;
    private readonly Questions _questions;
    private readonly TimeProvider _time;
    private readonly Localizer _localizer;
    private readonly PostedRefresh _refresh;
    private readonly ChangeQueue _changes = new();
    private ConnectionProfile? _connection;
    private ITimer? _silenceWatch;

    public AlertsViewModel(
        AlertChanges alertChanges,
        AlertEngine engine,
        Workspace workspace,
        Func<ConnectionProfile, AlertRule?, AlertEditorViewModel> createEditor,
        Func<ConnectionProfile, CommunicationEditorViewModel> createCommunicationEditor,
        SessionViewModel session,
        NotificationSender notifications,
        Questions questions,
        OperationMessage message,
        TimeProvider time,
        Localizer localizer)
    {
        (_alertChanges, _engine, _workspace, _createEditor, _createCommunicationEditor, Session, _notifications, _questions, Message, _time, _localizer) =
            (alertChanges, engine, workspace, createEditor, createCommunicationEditor, session, notifications, questions, message, time, localizer);
        Communication = new(this);
        _refresh = new(ShowStatuses);
        engine.Changed += (_, _) => _refresh.Request();
        var notice = new PostedRefresh(() => OnPropertyChanged(nameof(MissesNotifications)));
        notifications.Changed += (_, _) => notice.Request();
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            Communication.Refresh();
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

    /// <summary>Whether the user has only this screen to know what triggers.</summary>
    public bool MissesNotifications => _notifications.IsFailing;

    /// <summary>What triggered, also over other connections.</summary>
    public SessionViewModel Session { get; }

    /// <summary>The alert that is always there.</summary>
    public CommunicationRow Communication { get; }

    /// <summary>The others, by name.</summary>
    public ObservableCollection<AlertRow> Rows { get; } = [];

    public bool HasRows => Rows.Count > 0;

    public bool IsEmpty => !HasRows;

    /// <summary>The open modal, or null.</summary>
    [ObservableProperty]
    public partial AlertModalViewModel? Editor { get; private set; }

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
        Communication.Take(connection.Communication);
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

            row.Take(alert, connection.Variables);
        }

        ShowStatuses();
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
    private Task NewAsync() => OpenEditorAsync(() => _createEditor(_connection!, null));

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task EditAsync(AlertItem item) => OpenEditorAsync(() => item switch
    {
        AlertRow row => Rows.Contains(row) ? _createEditor(_connection!, row.Alert) : null,
        _ => _createCommunicationEditor(_connection!),
    });

    [RelayCommand]
    private Task ToggleAsync(AlertItem item) => StartAsync(item, () => _alertChanges.ToggleAsync(_connection!.Id, item));

    [RelayCommand]
    private Task ObserveAsync(AlertItem item) => StartAsync(item, () => _alertChanges.ObserveAsync(_connection!.Id, item));

    [RelayCommand]
    private Task EndSilenceAsync(AlertItem item) => SilenceAsync(item, null);

    /// <param name="period">Null ends the silence.</param>
    public Task SilenceAsync(AlertItem item, SilencePeriod? period) => StartAsync(item, () => _alertChanges.SilenceAsync(_connection!.Id, item, period));

    [RelayCommand]
    private async Task RemoveAsync(AlertItem item)
    {
        if (Editor is not null || item is not AlertRow row)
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
            await ChangeAsync(row, () => _alertChanges.RemoveAsync(_connection!.Id, row));
        }
    }

    /// <param name="create">Makes the modal, or gives null when what it would change is gone.</param>
    private async Task OpenEditorAsync(Func<AlertModalViewModel?> create)
    {
        if (Editor is not null)
        {
            return;
        }

        Message.Clear();

        // The modal must start from what the change before it stored. Mostly there is none.
        await WhenIdleAsync();
        if (Editor is not null || create() is not { } editor)
        {
            return;
        }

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

    private Task StartAsync(AlertItem item, Func<Task<SaveAlertOutcome>> change)
    {
        Message.Clear();
        return ChangeAsync(item, change);
    }

    /// <summary>Makes one change after the other. One about an alert that is gone by then does nothing.</summary>
    private Task ChangeAsync(AlertItem item, Func<Task<SaveAlertOutcome>> change) => _changes.RunAsync(async () =>
    {
        if (item is AlertRow row && !Rows.Contains(row))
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

    /// <summary>Shows what each alert is doing now.</summary>
    private void ShowStatuses()
    {
        var now = _time.GetUtcNow();
        List<DateTimeOffset?> ends = [Communication.Show(new(_engine.CommunicationState, []), now), .. Rows.Select(row => row.Show(_engine.StatusOf(row.Alert.Id), now))];

        // Nothing else may happen when the first silence ends. A clock that was set back may leave it months away, which no timer accepts.
        _silenceWatch?.Dispose();
        _silenceWatch = ends.Min() is { } end ? _time.CreateTimer(_ => _refresh.Request(), null, end - now < _longestWait ? end - now : _longestWait, Timeout.InfiniteTimeSpan) : null;
    }

    /// <summary>Shows and evaluates what is stored now, which may be more than the last change.</summary>
    private void Apply()
    {
        var stored = _workspace.Profiles.Single(profile => profile.Id == _connection!.Id);
        _engine.Update(stored);
        Show(stored);
        Changed?.Invoke(this, stored);
    }
}
