using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace OpenModbus.Desktop.Screens.Variables.Components;

internal sealed partial class VariableTable : UserControl
{
    private TopLevel? _window;

    public VariableTable() => InitializeComponent();

    /// <summary>The variable that the user came to see may be far down the list. The focus goes to it, as the eyes do.</summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (DataContext is VariablesViewModel table && table.Rows.FirstOrDefault(row => row.IsHighlighted) is { } row)
        {
            VariableRows.ScrollIntoView(row);
            VariableRows.ContainerFromItem(row)?.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Name == "VariableActions")?.Focus();
            WatchWindow();
        }
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        StopWatching();
        base.OnUnloaded(e);
    }

    // A click where nothing takes the focus must count too, also one that a control handles, so the focus alone is not enough.
    private void WatchWindow()
    {
        StopWatching();
        _window = TopLevel.GetTopLevel(this);
        _window?.AddHandler(PointerPressedEvent, OnUserWent, RoutingStrategies.Tunnel, handledEventsToo: true);
        _window?.AddHandler(GotFocusEvent, OnUserWent, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void StopWatching()
    {
        _window?.RemoveHandler(PointerPressedEvent, OnUserWent);
        _window?.RemoveHandler(GotFocusEvent, OnUserWent);
        _window = null;
    }

    /// <summary>A variable stands out as long as the user stays in its row, whose menu has the same data.</summary>
    private void OnUserWent(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not StyledElement { DataContext: VariableRow { IsHighlighted: true } })
        {
            StopWatching();
            (DataContext as VariablesViewModel)?.Highlight([]);
        }
    }
}
