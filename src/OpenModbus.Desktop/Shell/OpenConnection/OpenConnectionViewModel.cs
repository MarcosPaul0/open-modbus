using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Reading;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Reading;
using OpenModbus.Desktop.Screens.Variables;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Shell;

/// <summary>The connection that is open: its state, its screens and the way back to the list.</summary>
internal sealed partial class OpenConnectionViewModel : ObservableObject
{
    private readonly DeviceSession _session;
    private readonly VariableObserver _observer;
    private readonly Questions _questions;
    private readonly Localizer _localizer;
    private ConnectionProfile? _connection;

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
        };
        var refresh = new PostedRefresh(() => IsConnected = session.IsConnected);
        session.ConnectionChanged += (_, _) => refresh.Request();
        variables.ReadingRequested += (_, _) => ShowsReading = true;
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
    [NotifyPropertyChangedFor(nameof(ConnectionState))]
    public partial bool IsConnected { get; private set; }

    public string ConnectionState => IsConnected ? Texts.Connected : Texts.Disconnected;

    /// <summary>One of the two screens below.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsVariables), nameof(ShowsReading))]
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
    [NotifyCanExecuteChangedFor(nameof(BackCommand))]
    private partial bool IsLeaving { get; set; }

    private bool IsStaying => !IsLeaving;

    /// <summary>Starts over with a connection that was just opened. Nothing of the previous one may stay on screen.</summary>
    public void Open(ConnectionProfile connection)
    {
        _connection = connection;
        Reading.Open(connection);
        Variables.Open(connection);
        _observer.Start(connection.Variables);
        Screen = Variables;
        IsConnected = _session.IsConnected;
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

            // A change that is still being stored would start observing again after the end.
            await Variables.WhenIdleAsync();
            await _observer.StopAsync();
            _session.Disconnect();
            IsConnected = false;
        }
        finally
        {
            IsLeaving = false;
        }

        Left?.Invoke(this, EventArgs.Empty);
    }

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
}
