using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Reading;
using OpenModbus.Desktop.Screens.Variables;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;

namespace OpenModbus.Desktop.Shell;

/// <summary>The connection that is open: its state, its screens and the way back to the list.</summary>
internal sealed partial class OpenConnectionViewModel : ObservableObject
{
    private readonly DeviceSession _session;
    private readonly VariableObserver _observer;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private ConnectionProfile? _connection;
    private ConnectionFailure? _notReconnected;

    public OpenConnectionViewModel(
        DeviceSession session,
        VariableObserver observer,
        VariablesViewModel variables,
        ReadingViewModel reading,
        Questions questions,
        Localizer localizer)
    {
        (_session, _observer, Variables, Reading, _questions, _localizer) = (session, observer, variables, reading, questions, localizer);
        Screen = variables;
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Texts));
            OnPropertyChanged(nameof(ConnectionState));
            OnPropertyChanged(nameof(Server));
            OnPropertyChanged(nameof(Notice));
        };
        var refresh = new PostedRefresh(Refresh);
        session.ConnectionChanged += (_, _) => refresh.Request();

        // Which variable made the connection drop is known only after it is closed.
        observer.Changed += (_, _) => refresh.Request();
        variables.ReadingRequested += (_, _) => ShowsReading = true;
        variables.Changed += (_, connection) => reading.Update(connection);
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

    public string? Name => _connection?.Name.Value;

    /// <summary>Where the values come from.</summary>
    public string? Server => _connection is { } connection ? Texts.Server(connection.Settings) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConnectionState), nameof(IsDropped))]
    [NotifyCanExecuteChangedFor(nameof(ReconnectCommand))]
    public partial bool IsConnected { get; private set; }

    public string ConnectionState => IsConnected ? Texts.Connected : Texts.Disconnected;

    /// <summary>Whether there is a connection on screen that is not open.</summary>
    public bool IsDropped => !IsConnected;

    /// <summary>Why the connection is not open, or null when the screen below already tells it.</summary>
    public string? Notice => (IsConnected, IsReconnecting, _notReconnected, _session.Drop) switch
    {
        (true, _, _, _) => null,
        (_, true, _, _) => Texts.Running,
        (_, _, { } failure, _) => Texts.NotReconnected(Reason(failure)),
        (_, _, _, { } failure) when _observer.DroppedBy is { } request => DroppedBy(request, Reason(failure)),
        (_, _, _, { } failure) when !(ShowsReading && Reading.HasDropped) => Texts.Dropped(Reason(failure)),
        _ => null,
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Notice))]
    [NotifyCanExecuteChangedFor(nameof(ReconnectCommand), nameof(CancelReconnectCommand))]
    public partial bool IsReconnecting { get; private set; }

    private bool CanReconnect => !IsConnected && !IsReconnecting && !IsLeaving;

    /// <summary>One of the two screens below.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsVariables), nameof(ShowsReading), nameof(Notice))]
    public partial object Screen { get; private set; }

    public bool ShowsVariables
    {
        get => Screen == Variables;
        set => Show(value ? Variables : Reading);
    }

    public bool ShowsReading
    {
        get => Screen == Reading;
        set => Show(value ? Reading : Variables);
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BackCommand), nameof(ReconnectCommand))]
    private partial bool IsLeaving { get; set; }

    private bool IsStaying => !IsLeaving;

    /// <summary>Starts over with a connection that was just opened. Nothing of the previous one may stay on screen.</summary>
    public void Open(ConnectionProfile connection)
    {
        _connection = connection;
        Reading.Open(connection);
        Variables.Open(connection);
        _observer.Start(connection);
        Screen = Variables;
        _notReconnected = null;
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

        IsLeaving = true;
        try
        {
            await Reading.StopAsync();
            ReconnectCommand.Cancel();
            await (ReconnectCommand.ExecutionTask ?? Task.CompletedTask);
            await _observer.StopAsync();

            // Nothing may come between the last change and the list, which would miss it.
            await Variables.WhenIdleAsync();
            _session.Disconnect();
            IsConnected = false;
        }
        finally
        {
            IsLeaving = false;
        }

        Left?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Opens the connection again. The values stay as they are until they are read again.</summary>
    [RelayCommand(CanExecute = nameof(CanReconnect))]
    private async Task ReconnectAsync(CancellationToken cancellationToken)
    {
        IsReconnecting = true;
        try
        {
            _notReconnected = await _session.ConnectAsync(_connection!.Settings, cancellationToken);
        }
        finally
        {
            IsReconnecting = false;
        }

        Refresh();
    }

    [RelayCommand(CanExecute = nameof(IsReconnecting))]
    private void CancelReconnect() => ReconnectCommand.Cancel();

    private void Refresh()
    {
        IsConnected = _session.IsConnected;
        if (IsConnected)
        {
            _notReconnected = null;
            Reading.ForgetDrop();
        }

        OnPropertyChanged(nameof(Notice));
    }

    /// <summary>Only one of the variables of a request may be the cause, and nobody knows which.</summary>
    private string DroppedBy(PlannedRequest request, string reason) => request.Variables is [var variable]
        ? Texts.DroppedBy(variable.Name.Value, reason)
        : Texts.DroppedByGroup(Texts.Addresses(request.Range), reason);

    private string Reason(ConnectionFailure failure) => Texts.Failure(failure, _connection!.Settings.Timeout.Value);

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

    private void Show(object screen) => Screen = screen;

    // What stands out answers one click, and means nothing when the user comes back later.
    partial void OnScreenChanged(object value)
    {
        if (value != Variables)
        {
            Variables.Highlight([]);
        }
    }
}
