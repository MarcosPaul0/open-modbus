using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Desktop.Components.Ui;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Alerts;
using OpenModbus.Desktop.Screens.Reading;
using OpenModbus.Desktop.Screens.Variables;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Shell;

/// <summary>The connection that is open: its state, its screens and the way back to the list.</summary>
internal sealed partial class OpenConnectionViewModel : ObservableObject
{
    private readonly DeviceSession _session;
    private readonly Reconnector _reconnector;
    private readonly VariableObserver _observer;
    private readonly AlertEngine _engine;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private ConnectionProfile? _connection;

    public OpenConnectionViewModel(
        DeviceSession session,
        Reconnector reconnector,
        VariableObserver observer,
        AlertEngine engine,
        VariablesViewModel variables,
        ReadingViewModel reading,
        AlertsViewModel alerts,
        ExitRequest exit,
        Questions questions,
        Localizer localizer)
    {
        (_session, _reconnector, _observer, _engine, Variables, Reading, Alerts, Exit, _questions, _localizer) = (session, reconnector, observer, engine, variables, reading, alerts, exit, questions, localizer);
        Screen = variables;
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(Server));
            ShowStatus();
        };
        var refresh = new PostedRefresh(Refresh);
        reconnector.Changed += (_, _) => refresh.Request();

        // Which variable made the connection drop is known only after it is closed.
        observer.Changed += (_, _) => refresh.Request();
        variables.ReadingRequested += (_, _) => ShowsReading = true;
        variables.Changed += (_, connection) =>
        {
            reading.Update(connection);
            alerts.Show(connection);
        };
        alerts.Changed += (_, connection) =>
        {
            reading.Update(connection);
            variables.Show(connection);
        };
        variables.PropertyChanged += OnModalChanged;
        alerts.PropertyChanged += OnModalChanged;
        reading.ObservedRequested += (_, observed) =>
        {
            variables.Message.Clear();
            variables.Highlight(observed);
            ShowsVariables = true;
        };
        reading.ObserveRequested += async (_, start) =>
        {
            reading.Message.Clear();
            if (await variables.NewAtAsync(start))
            {
                reading.Message.ShowSuccess(texts => texts.VariableSaved);
            }
        };
    }

    /// <summary>The user is done with this connection, which is closed now.</summary>
    public event EventHandler? Left;

    public Texts Texts => _localizer.Texts;

    public VariablesViewModel Variables { get; }

    public ReadingViewModel Reading { get; }

    public AlertsViewModel Alerts { get; }

    public ExitRequest Exit { get; }

    /// <summary>The open modal of any of the screens, or null.</summary>
    public object? Modal => (object?)Variables.Editor ?? Alerts.Editor;

    public string? Name => _connection?.Name.Value;

    /// <summary>Where the values come from.</summary>
    public string? Server => _connection is { } connection ? Texts.Server(connection.Settings) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDropped))]
    [NotifyCanExecuteChangedFor(nameof(ReconnectCommand))]
    private partial ConnectionStatus Status { get; set; } = new ConnectionStatus.Connected();

    public bool IsConnected => Status is ConnectionStatus.Connected;

    /// <summary>Whether there is a connection on screen that is not open.</summary>
    public bool IsDropped => !IsConnected;

    public string ConnectionState => IsConnected ? Texts.Connected : Texts.Reconnecting;

    public BadgeTone StateTone => IsConnected ? BadgeTone.Success : BadgeTone.Warning;

    /// <summary>Why the connection dropped or never opened, or null when the screen below already tells it.</summary>
    public string? Notice => Status switch
    {
        ConnectionStatus.Reconnecting({ } cause, _, _, _) => Dropped(cause),
        ConnectionStatus.Reconnecting(null, { } failure, _, _) => Texts.NotConnected(Name!, Reason(failure)),
        _ => null,
    };

    /// <summary>What is being done about it, or null while the connection is open.</summary>
    public string? Progress => Status switch
    {
        ConnectionStatus.Reconnecting(_, _, var attempt, null) => Texts.RunningAttempt(attempt),
        ConnectionStatus.Reconnecting(_, null, var attempt, { } seconds) => Texts.NextAttempt(attempt, seconds),
        ConnectionStatus.Reconnecting(null, _, var attempt, { } seconds) => Texts.NextAttempt(attempt, seconds),
        ConnectionStatus.Reconnecting(_, { } failure, var attempt, { } seconds) =>
            $"{Texts.NotReconnected(Reason(failure))} {Texts.NextAttempt(attempt, seconds)}",
        _ => null,
    };

    private bool CanReconnect => !IsLeaving && Status is ConnectionStatus.Reconnecting { SecondsLeft: not null };

    /// <summary>One of the three screens below.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsVariables), nameof(ShowsReading), nameof(ShowsAlerts), nameof(Notice))]
    public partial object Screen { get; private set; }

    public bool ShowsVariables
    {
        get => Screen == Variables;
        set => Show(value, Variables);
    }

    public bool ShowsReading
    {
        get => Screen == Reading;
        set => Show(value, Reading);
    }

    public bool ShowsAlerts
    {
        get => Screen == Alerts;
        set => Show(value, Alerts);
    }

    /// <summary>Whether the window is neither hidden nor minimized.</summary>
    public bool IsWindowOnScreen
    {
        get;
        set
        {
            field = value;
            WatchAlerts();
        }
    } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BackCommand), nameof(ReconnectCommand))]
    private partial bool IsLeaving { get; set; }

    private bool IsStaying => !IsLeaving;

    /// <summary>Starts over with a connection. Nothing of the previous one may stay on screen.</summary>
    /// <param name="isOpen">Whether it was just opened. Otherwise it is opened in the background, for as long as it takes.</param>
    public void Open(ConnectionProfile connection, bool isOpen = true)
    {
        _connection = connection;
        Reading.Open(connection);
        Variables.Open(connection);
        Alerts.Open(connection);

        // Before anything can trigger, because what happens while the alerts are not on screen counts as not seen.
        Screen = Variables;
        _engine.Start(connection, isOpen);
        _observer.Start(connection);
        _reconnector.Start(connection, isOpen);
        Refresh();
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Server));
    }

    /// <summary>Returns to the list. An open connection ends with it, so the user is asked first.</summary>
    // It stays enabled under the warning, which covers it, so that the focus can return to it.
    [RelayCommand(CanExecute = nameof(IsStaying), AllowConcurrentExecutions = true)]
    private async Task BackAsync()
    {
        if ((_session.IsConnected || Reading.IsRunning) && !await MayDisconnectAsync())
        {
            return;
        }

        try
        {
            await StopAsync();
        }
        finally
        {
            IsLeaving = false;
        }

        Left?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ends what runs over the connection and closes it. Without one on screen there is nothing to end.</summary>
    public async Task StopAsync()
    {
        // First, because nothing that ends from now on is news.
        _engine.Stop();
        IsLeaving = true;

        // Before the rest, because cancelling a read closes the connection, and leaving it is not a drop.
        await _reconnector.StopAsync();
        await Reading.StopAsync();
        await _observer.StopAsync();

        // Nothing may come between the last change and the list, which would miss it.
        await Variables.WhenIdleAsync();
        await Alerts.WhenIdleAsync();
        _session.Disconnect();
        Variables.Close();
    }

    /// <summary>Tries now to open the connection again. The values stay as they are until they are read again.</summary>
    [RelayCommand(CanExecute = nameof(CanReconnect))]
    private async Task ReconnectAsync()
    {
        await _reconnector.ReconnectNowAsync();
        Refresh();
    }

    private void Refresh()
    {
        Status = _reconnector.Status;
        if (IsConnected)
        {
            Reading.ForgetDrop();
        }

        ShowStatus();
    }

    private void ShowStatus()
    {
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(ConnectionState));
        OnPropertyChanged(nameof(StateTone));
        OnPropertyChanged(nameof(Notice));
        OnPropertyChanged(nameof(Progress));
    }

    private string? Dropped(ConnectionFailure cause) => (ShowsReading && Reading.HasDropped, _observer.DroppedBy) switch
    {
        (_, { } request) => DroppedBy(request, Reason(cause)),
        (true, _) => null,
        _ => Texts.Dropped(Reason(cause)),
    };

    /// <summary>Only one of the variables of a request may be the cause, and nobody knows which.</summary>
    private string DroppedBy(PlannedRequest request, string reason) => request.Variables is [var variable]
        ? Texts.DroppedBy(variable.Name.Value, reason)
        : Texts.DroppedByGroup(Texts.Addresses(request.Range), reason);

    private string Reason(ConnectionFailure failure) => Texts.Failure(failure, _connection!.Settings);

    private async Task<bool> MayDisconnectAsync()
    {
        var name = _connection!.Name.Value;
        return await _questions.AskAsync(new(
            _localizer,
            texts => texts.DisconnectTitle,
            texts => texts.DisconnectWarning(name),
            texts => texts.Disconnect,
            texts => texts.Cancel)) == Answer.Confirm;
    }

    // Each button also tells when it is not the chosen one any more, and the one that is tells it by itself.
    private void Show(bool isChosen, object screen) => Screen = isChosen ? screen : Screen;

    private void OnModalChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VariablesViewModel.Editor))
        {
            OnPropertyChanged(nameof(Modal));
        }
    }

    // What stands out answers one click, and means nothing when the user comes back later.
    partial void OnScreenChanged(object value)
    {
        if (value != Variables)
        {
            Variables.Highlight([]);
        }

        // A one-off reading is only for who looks at it.
        if (value != Reading)
        {
            Reading.Pause();
        }

        WatchAlerts();
    }

    /// <summary>Nobody sees the alerts behind a closed window, whatever its screen is.</summary>
    private void WatchAlerts() => Alerts.Session.Watch(IsWindowOnScreen && ShowsAlerts);
}
