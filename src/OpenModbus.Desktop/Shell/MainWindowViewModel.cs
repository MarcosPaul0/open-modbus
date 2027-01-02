using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Application.Configuration;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Screens.Connections;
using OpenModbus.Desktop.Screens.Settings;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Desktop.Shell;

/// <summary>Decides which screen the window shows. The screens do not know each other.</summary>
internal sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly FinishWriting _finish;

    public MainWindowViewModel(
        ConnectionsViewModel connections,
        OpenConnectionViewModel open,
        SettingsViewModel settings,
        Questions questions,
        RememberOpenConnection remember,
        FinishWriting finish)
    {
        (Connections, OpenConnection, Settings, Questions, _finish) = (connections, open, settings, questions, finish);
        Screen = connections;
        connections.Connected += (_, connection) =>
        {
            open.Open(connection);
            Screen = open;

            // Nobody waits for it, and a failure goes to the log.
            _ = remember.ExecuteAsync(connection.Id);
        };
        connections.SettingsRequested += (_, _) =>
        {
            settings.Open();
            Screen = settings;
        };
        open.Left += (_, _) =>
        {
            // Its variables may have changed, and every action of the list works on what a row holds.
            connections.Refresh();
            Screen = connections;
            _ = remember.ExecuteAsync(null);
        };
        settings.Left += (_, _) => Screen = connections;
    }

    public string Title => "OpenModbus";

    public ConnectionsViewModel Connections { get; }

    public OpenConnectionViewModel OpenConnection { get; }

    public SettingsViewModel Settings { get; }

    public Questions Questions { get; }

    [ObservableProperty]
    public partial object Screen { get; private set; }

    /// <summary>Goes on with the connection of the last run, whose server may not answer yet.</summary>
    public void GoOnWith(ConnectionProfile connection)
    {
        OpenConnection.Open(connection, isOpen: false);
        Screen = OpenConnection;
    }

    /// <summary>Goes to the alerts of the connection on screen, unless it would take the user away from a form or a question.</summary>
    public void ShowAlerts()
    {
        if (Screen == OpenConnection && OpenConnection.Modal is null && Questions.Current is null)
        {
            OpenConnection.ShowsAlerts = true;
        }
    }

    /// <summary>Waits for what is being written and asks about what was not saved.</summary>
    /// <returns>Whether the application may end now.</returns>
    public async Task<bool> PrepareToExitAsync()
    {
        // What was asked before is about an action that the user does not want any more.
        await Questions.WithdrawAsync();
        await Settings.WhenIdleAsync();
        await Connections.WhenIdleAsync();
        await OpenConnection.Variables.WhenIdleAsync();
        await OpenConnection.Alerts.WhenIdleAsync();
        return (Connections.Editor is not { } connection || await connection.MayCloseAsync())
            && (OpenConnection.Variables.Editor is not { } variable || await variable.MayCloseAsync())
            && (OpenConnection.Alerts.Editor is not { } alert || await alert.MayCloseAsync());
    }

    /// <summary>Ends whatever runs, on any screen. Nothing starts afterwards.</summary>
    public async Task StopAsync()
    {
        await Connections.StopAsync();
        await OpenConnection.StopAsync();
        await _finish.ExecuteAsync();
    }
}
