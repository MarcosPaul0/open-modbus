using CommunityToolkit.Mvvm.ComponentModel;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Screens.Connections;
using OpenModbus.Desktop.Screens.Reading;
using OpenModbus.Desktop.Screens.Settings;

namespace OpenModbus.Desktop.Shell;

/// <summary>Decides which screen the window shows. The screens do not know each other.</summary>
internal sealed partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(ConnectionsViewModel connections, ReadingViewModel reading, SettingsViewModel settings, Questions questions)
    {
        (Connections, Reading, Settings, Questions) = (connections, reading, settings, questions);
        Screen = connections;
        connections.Connected += (_, connection) =>
        {
            reading.Open(connection);
            Screen = reading;
        };
        connections.SettingsRequested += (_, _) =>
        {
            settings.Open();
            Screen = settings;
        };
        reading.Left += (_, _) => Screen = connections;
        settings.Left += (_, _) => Screen = connections;
    }

    public string Title => "OpenModbus";

    public ConnectionsViewModel Connections { get; }

    public ReadingViewModel Reading { get; }

    public SettingsViewModel Settings { get; }

    public Questions Questions { get; }

    [ObservableProperty]
    public partial object Screen { get; private set; }

    /// <summary>Whether the window may close at once, with nothing to ask and nothing to wait for.</summary>
    public bool CanClose => Questions.Current is null && Connections is { IsBusy: false, Editor: null } && Settings.IsIdle;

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

        // A question may have opened during the wait, and it needs its answer first.
        return Questions.Current is null && (Connections.Editor is not { } editor || await editor.MayCloseAsync());
    }
}
