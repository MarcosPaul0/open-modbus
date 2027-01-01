using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Screens.Connections;
using OpenModbus.Desktop.Screens.Settings;

namespace OpenModbus.Desktop.Shell;

/// <summary>Decides which screen the window shows. The screens do not know each other.</summary>
internal sealed partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(ConnectionsViewModel connections, OpenConnectionViewModel open, SettingsViewModel settings, Questions questions)
    {
        (Connections, OpenConnection, Settings, Questions) = (connections, open, settings, questions);
        Screen = connections;
        connections.Connected += (_, connection) =>
        {
            open.Open(connection);
            Screen = open;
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

    /// <summary>Whether the window may close at once, with nothing to ask and nothing to wait for.</summary>
    public bool CanClose => Questions.Current is null && Connections is { IsBusy: false, Editor: null } && OpenConnection.Variables.IsIdle && OpenConnection.Alerts.IsIdle && Settings.IsIdle;

    /// <summary>Waits for what is being written and asks about what was not saved.</summary>
    /// <returns>Whether the window may close now.</returns>
    public async Task<bool> PrepareToCloseAsync()
    {
        if (Questions.Current is not null)
        {
            return false;
        }

        await Settings.WhenIdleAsync();
        await Connections.WhenIdleAsync();
        await OpenConnection.Variables.WhenIdleAsync();
        await OpenConnection.Alerts.WhenIdleAsync();

        // A question may have opened during the wait, and it needs its answer first.
        return Questions.Current is null
            && (Connections.Editor is not { } connection || await connection.MayCloseAsync())
            && (OpenConnection.Variables.Editor is not { } variable || await variable.MayCloseAsync())
            && (OpenConnection.Alerts.Editor is not { } alert || await alert.MayCloseAsync());
    }
}
