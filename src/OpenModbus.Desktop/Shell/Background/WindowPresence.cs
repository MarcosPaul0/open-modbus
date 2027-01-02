using Avalonia;
using Avalonia.Controls;
using OpenModbus.Application.Background;
using OpenModbus.Desktop.Interaction;

namespace OpenModbus.Desktop.Shell;

/// <summary>
/// Shows, hides and minimizes the window. Closing it only takes it away from the user, and never ends the
/// application, so there must always be a way back: the icon in the tray or, without one, the task bar.
/// </summary>
internal sealed class WindowPresence
{
    private readonly ITrayPresence _tray;
    private readonly OpenConnectionViewModel _open;
    private readonly BackgroundExplanation _explanation;
    private readonly PostedRefresh _followTray;
    private Window? _window;
    private WindowState _shownAs = WindowState.Normal;
    private bool _mayClose;

    public WindowPresence(ITrayPresence tray, OpenConnectionViewModel open, BackgroundExplanation explanation)
    {
        (_tray, _open, _explanation, _followTray) = (tray, open, explanation, new(FollowTray));
        tray.Changed += (_, _) => _followTray.Request();
    }

    /// <summary>Takes care of the window from now on.</summary>
    public void Attach(Window window)
    {
        _window = window;
        window.Closing += OnClosing;
        window.PropertyChanged += (_, change) =>
        {
            if (change.Property == Window.WindowStateProperty || change.Property == Visual.IsVisibleProperty)
            {
                Follow(window);
            }
        };
        Follow(window);
    }

    /// <summary>Brings the window back as it was, in front of the others.</summary>
    public void Show()
    {
        if (_window is not { } window || _mayClose)
        {
            return;
        }

        window.Show();
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = _shownAs;
        }

        window.Activate();
    }

    /// <summary>Closes the window for good, because the application ends.</summary>
    public void End()
    {
        _mayClose = true;
        _window?.Close();
    }

    private void Follow(Window window)
    {
        var isMinimized = window.WindowState == WindowState.Minimized;
        _shownAs = isMinimized ? _shownAs : window.WindowState;
        _open.IsWindowOnScreen = window.IsVisible && !isMinimized;
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        // Nothing may hold the end of the application or of the session of the user.
        if (_mayClose || e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
        {
            return;
        }

        e.Cancel = true;
        _open.Reading.Pause();
        if (_tray.IsAvailable)
        {
            _window!.Hide();
            _ = _explanation.TellAsync();
        }
        else
        {
            _window!.WindowState = WindowState.Minimized;
        }
    }

    private void FollowTray()
    {
        if (!_tray.IsAvailable && !_mayClose && _window is { IsVisible: false } window)
        {
            // In this order, because X11 ignores a state that is set before the window is shown.
            window.Show();
            window.WindowState = WindowState.Minimized;
        }
    }
}
