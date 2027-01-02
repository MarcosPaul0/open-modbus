using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Desktop.Interaction;
using OpenModbus.Desktop.Localization;
using OpenModbus.Desktop.Screens.Variables;

namespace OpenModbus.Desktop.Shell;

/// <summary>What the icon in the tray offers, in the language of the application.</summary>
internal sealed partial class TrayMenu : ObservableObject
{
    private readonly WindowPresence _presence;
    private readonly MainWindowViewModel _shown;
    private readonly ExitRequest _exit;
    private readonly Localizer _localizer;

    public TrayMenu(WindowPresence presence, MainWindowViewModel shown, ExitRequest exit, Localizer localizer)
    {
        (_presence, _shown, _exit, _localizer) = (presence, shown, exit, localizer);
        localizer.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(OpenText));
            OnPropertyChanged(nameof(PauseText));
            OnPropertyChanged(nameof(ExitText));
        };
        shown.PropertyChanged += OnShownChanged;
        Variables.PropertyChanged += OnVariablesChanged;
        Variables.TogglePauseAllCommand.CanExecuteChanged += (_, _) => ShowPause();
    }

    public string OpenText => _localizer.Texts.OpenWindow;

    /// <summary>The same as in "Variables", while a connection is on screen.</summary>
    public string PauseText => HasConnection ? Variables.PauseAllText : _localizer.Texts.PauseAll;

    public string ExitText => _exit.Text;

    private VariablesViewModel Variables => _shown.OpenConnection.Variables;

    // The variables of the last connection are still known after the return to the list.
    private bool HasConnection => _shown.Screen == _shown.OpenConnection;

    private bool CanPause => HasConnection && Variables.TogglePauseAllCommand.CanExecute(null);

    [RelayCommand]
    private void Open() => _presence.Show();

    [RelayCommand(CanExecute = nameof(CanPause))]
    private void TogglePause() => Variables.TogglePauseAllCommand.Execute(null);

    [RelayCommand]
    private void Exit() => _exit.AskCommand.Execute(null);

    private void OnShownChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.Screen))
        {
            ShowPause();
        }
    }

    private void OnVariablesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VariablesViewModel.PauseAllText))
        {
            ShowPause();
        }
    }

    private void ShowPause()
    {
        OnPropertyChanged(nameof(PauseText));
        TogglePauseCommand.NotifyCanExecuteChanged();
    }
}
