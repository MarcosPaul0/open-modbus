using Avalonia.Controls;

namespace OpenModbus.Desktop.Shell;

internal sealed partial class MainWindow : Window
{
    private bool _isPreparing;
    private bool _mayClose;

    public MainWindow() => InitializeComponent();

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!_mayClose && DataContext is MainWindowViewModel { CanClose: false } shown)
        {
            e.Cancel = true;
            _ = CloseWhenReadyAsync(shown);
        }
    }

    private async Task CloseWhenReadyAsync(MainWindowViewModel shown)
    {
        if (_isPreparing)
        {
            return;
        }

        _isPreparing = true;
        try
        {
            _mayClose = await shown.PrepareToCloseAsync();
        }
        finally
        {
            _isPreparing = false;
        }

        if (_mayClose)
        {
            Close();
        }
    }
}
