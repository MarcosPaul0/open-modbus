using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace OpenModbus.Desktop.Screens.Connections.Components;

/// <summary>Takes the focus while the modal is open, and gives it back.</summary>
internal sealed partial class ConnectionEditor : UserControl
{
    private TopLevel? _window;
    private Control? _screen;
    private IInputElement? _focusedBefore;
    private Control? _pressed;

    public ConnectionEditor()
    {
        InitializeComponent();
        Test.Click += (_, _) => _pressed = Test;
        Save.Click += (_, _) => _pressed = Save;
        foreach (var button in new Control[] { Test, StopTest, Save })
        {
            button.PropertyChanged += OnButtonChanged;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this);
        _screen = this.FindAncestorOfType<ConnectionsView>();

        // A test disables the control that has the focus, and then no key reaches the modal itself.
        _window?.AddHandler(KeyDownEvent, OnWindowKeyDown);
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        _focusedBefore = _window?.FocusManager?.GetFocusedElement();
        EditName.Focus();
        EditName.SelectAll();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _window?.RemoveHandler(KeyDownEvent, OnWindowKeyDown);

        // A row that was stored again is another control now.
        if (_focusedBefore is not Visual before || TopLevel.GetTopLevel(before) is null || !_focusedBefore.Focus())
        {
            _screen?.FindControl<Control>("NewConnection")?.Focus();
        }
    }

    /// <summary>A test and a save disable the button that started them, which drops the focus. This picks it up again.</summary>
    private void OnButtonChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != IsEffectivelyEnabledProperty || sender is not Control { IsEffectivelyEnabled: true } button || (button != StopTest && button != _pressed))
        {
            return;
        }

        // Wherever else the user went in the meantime, the focus stays.
        var focused = _window?.FocusManager?.GetFocusedElement();
        if (focused is null || focused == StopTest)
        {
            button.Focus();
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !e.Handled && DataContext is ConnectionEditorViewModel editor && editor.CancelCommand.CanExecute(null))
        {
            editor.CancelCommand.Execute(null);
            e.Handled = true;
        }
    }
}
