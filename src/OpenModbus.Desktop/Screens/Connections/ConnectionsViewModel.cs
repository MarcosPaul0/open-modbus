using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Application.Connections;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Screens.Connections;

internal sealed partial class ConnectionsViewModel : ObservableObject
{
    private readonly DeviceSession _session;
    private readonly Localizer _localizer;

    public ConnectionsViewModel(DeviceSession session, ProfilesViewModel profiles, Localizer localizer)
    {
        (_session, Profiles, _localizer) = (session, profiles, localizer);
        profiles.PropertyChanged += (_, change) =>
        {
            // The profile on the form changes only inside an action, or with the selection.
            if (change.PropertyName is nameof(ProfilesViewModel.IsBusy) or nameof(ProfilesViewModel.Selected))
            {
                ConnectCommand.NotifyCanExecuteChanged();
                TestCommand.NotifyCanExecuteChanged();
            }
        };
        localizer.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Texts));
    }

    /// <summary>The session is connected to this profile.</summary>
    public event EventHandler<ConnectionProfile>? Connected;

    public Texts Texts => _localizer.Texts;

    public ProfilesViewModel Profiles { get; }

    public OperationMessage Message => Profiles.Message;

    public InputField Name => Profiles.Form.Name;

    public InputField Host => Profiles.Form.Host;

    public InputField Port => Profiles.Form.Port;

    public InputField Unit => Profiles.Form.Unit;

    public InputField Timeout => Profiles.Form.Timeout;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand), nameof(TestCommand), nameof(CancelCommand))]
    public partial bool IsRunning { get; private set; }

    private bool IsIdle => !IsRunning && !Profiles.IsBusy;

    private bool CanConnect => IsIdle && Profiles.Form.Profile is not null;

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        if (!await Profiles.SettleFormAsync())
        {
            return;
        }

        var profile = Profiles.Form.Profile!;
        ConnectionFailure? failure = null;
        await RunAsync(async () => failure = await _session.ConnectAsync(profile.Settings, cancellationToken));
        switch (failure)
        {
            case null:
                Connected?.Invoke(this, profile);
                break;
            case ConnectionFailure.Cancelled:
                Message.ShowFailure(texts => texts.Cancelled);
                break;
            case { } reason:
                Message.ShowFailure(texts => texts.NotConnected(profile.Name.Value, texts.Failure(reason, profile.Settings.Timeout.Value)));
                break;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task TestAsync(CancellationToken cancellationToken)
    {
        if (Profiles.Form.CreateSettings() is not { } settings)
        {
            return;
        }

        var (unit, timeout) = (settings.Unit.Value, settings.Timeout.Value);
        await RunAsync(async () =>
        {
            var outcome = await _session.TestAsync(settings, cancellationToken);
            if (outcome is TestOutcome.Succeeded)
            {
                Message.ShowSuccess(texts => texts.TestSucceeded);
                return;
            }

            Message.ShowFailure(outcome switch
            {
                TestOutcome.GatewayFailed(var code) => texts => texts.TestFailed(texts.DeviceException(code)),
                TestOutcome.NoAnswer => texts => texts.TestNoAnswer(unit, timeout),
                TestOutcome.Failed(var failure) => texts => texts.Failure(failure, timeout),
                _ => throw new UnreachableException(),
            });
        });
    }

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Cancel()
    {
        ConnectCommand.Cancel();
        TestCommand.Cancel();
    }

    partial void OnIsRunningChanged(bool value) => Profiles.IsDeviceBusy = value;

    private async Task RunAsync(Func<Task> operation)
    {
        Message.Clear();
        IsRunning = true;
        try
        {
            await operation();
        }
        finally
        {
            IsRunning = false;
        }
    }
}
