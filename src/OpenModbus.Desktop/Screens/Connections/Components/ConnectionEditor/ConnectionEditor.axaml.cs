using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using OpenModbus.Desktop.Components.Ui;

namespace OpenModbus.Desktop.Screens.Connections.Components;

internal sealed partial class ConnectionEditor : UserControl
{
    private ConnectionEditorViewModel? _shown;

    public ConnectionEditor()
    {
        InitializeComponent();
        _ = new ModalFocus(this, EditName, "NewConnection", () => (DataContext as ConnectionEditorViewModel)?.CancelCommand, StopTest, Test, Save);
    }

    // Each opening has its own ViewModel, which dies with the modal.
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is not ConnectionEditorViewModel editor || editor == _shown)
        {
            return;
        }

        _shown = editor;
        editor.SaveCommand.PropertyChanged += OnCommandChanged;
        editor.TestCommand.PropertyChanged += OnCommandChanged;
        editor.Form.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(ProfileForm.ShowsAdvanced) && editor.Form.ShowsAdvanced)
            {
                Dispatcher.UIThread.Post(() => AdvancedFields.BringIntoView(), DispatcherPriority.Loaded);
            }
        };
    }

    /// <summary>In a small window a refused field may be out of sight, and the click would seem to do nothing.</summary>
    private void OnCommandChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(IAsyncRelayCommand.IsRunning) && sender is IAsyncRelayCommand { IsRunning: false })
        {
            Dispatcher.UIThread.Post(ShowRefused, DispatcherPriority.Background);
        }
    }

    /// <summary>From the last to the first, so that all of them are in sight where they fit, and the first one always is.</summary>
    private void ShowRefused()
    {
        foreach (var field in this.GetVisualDescendants().OfType<Field>().Where(field => field.Error is not null && field.IsEffectivelyVisible).Reverse())
        {
            field.BringIntoView();
        }
    }
}
