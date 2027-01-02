using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Platform;
using OpenModbus.Application.Background;
using OpenModbus.Desktop.Interaction;

namespace OpenModbus.Desktop.Shell;

/// <summary>Keeps the icon in the tray, while there is one, and its menu.</summary>
internal sealed class TrayPresenter : IDisposable
{
    private static readonly Uri _icon = new("avares://OpenModbus.Desktop/Shell/Background/openmodbus.ico");

    private readonly Avalonia.Application _application;
    private readonly ITrayPresence _tray;
    private readonly TrayMenu _menu;
    private readonly PostedRefresh _followTray;
    private readonly NativeMenuItem _open;
    private readonly NativeMenuItem _pause;
    private readonly NativeMenuItem _exit;

    public TrayPresenter(Avalonia.Application application, ITrayPresence tray, TrayMenu menu)
    {
        (_application, _tray, _menu) = (application, tray, menu);
        _open = new() { Command = menu.OpenCommand };
        _pause = new() { Command = menu.TogglePauseCommand };
        _exit = new() { Command = menu.ExitCommand };
        Icon = new()
        {
            Icon = new(AssetLoader.Open(_icon)),
            ToolTipText = "OpenModbus",
            Menu = [_open, _pause, _exit],
            Command = menu.OpenCommand,
            IsVisible = tray.IsAvailable,
        };
        ShowTexts();
        menu.PropertyChanged += OnMenuChanged;
        _followTray = new(() => Icon.IsVisible = tray.IsAvailable);
        tray.Changed += OnTrayChanged;
        TrayIcon.SetIcons(application, [Icon]);
    }

    public TrayIcon Icon { get; }

    /// <summary>Takes the icon away, which some systems would otherwise leave there.</summary>
    public void Dispose()
    {
        _tray.Changed -= OnTrayChanged;
        _menu.PropertyChanged -= OnMenuChanged;
        Icon.IsVisible = false;
        TrayIcon.SetIcons(_application, []);
        Icon.Dispose();
    }

    private void OnTrayChanged(object? sender, EventArgs e) => _followTray.Request();

    private void OnMenuChanged(object? sender, PropertyChangedEventArgs e) => ShowTexts();

    private void ShowTexts() => (_open.Header, _pause.Header, _exit.Header) = (_menu.OpenText, _menu.PauseText, _menu.ExitText);
}
