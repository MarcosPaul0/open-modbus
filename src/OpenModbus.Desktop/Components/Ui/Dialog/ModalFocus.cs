using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace OpenModbus.Desktop.Components.Ui;

/// <summary>
/// Takes the focus while a form is open over the window, keeps it there when an action disables
/// the button that started it, and gives it back at the end. Escape cancels the form.
/// </summary>
internal sealed class ModalFocus
{
    private readonly Control _modal;
    private readonly Control _first;
    private readonly string _fallback;
    private readonly Func<ICommand?> _cancel;
    private readonly Control? _stop;
    private TopLevel? _window;
    private IInputElement? _focusedBefore;
    private Control? _pressed;

    /// <param name="first">The control that starts with the focus.</param>
    /// <param name="fallback">The name of the control that gets the focus when the one that opened the form is gone.</param>
    /// <param name="cancel">What Escape does.</param>
    /// <param name="stop">The button that takes the place of the others while something runs, if there is one.</param>
    /// <param name="starters">The buttons that are disabled by what they start.</param>
    public ModalFocus(Control modal, Control first, string fallback, Func<ICommand?> cancel, Control? stop, params Avalonia.Controls.Button[] starters)
    {
        (_modal, _first, _fallback, _cancel, _stop) = (modal, first, fallback, cancel, stop);
        modal.AttachedToVisualTree += OnAttached;
        modal.Loaded += OnLoaded;
        modal.DetachedFromVisualTree += OnDetached;
        foreach (var starter in starters)
        {
            starter.Click += (_, _) => _pressed = starter;
            starter.PropertyChanged += OnButtonChanged;
        }

        if (stop is not null)
        {
            stop.PropertyChanged += OnButtonChanged;
        }
    }

    private void OnAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _window = TopLevel.GetTopLevel(_modal);

        // An action may disable the control that has the focus, and then no key reaches the modal itself.
        _window?.AddHandler(InputElement.KeyDownEvent, OnWindowKeyDown);
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _focusedBefore = _window?.FocusManager?.GetFocusedElement();
        _first.Focus();
        (_first as TextBox)?.SelectAll();
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _window?.RemoveHandler(InputElement.KeyDownEvent, OnWindowKeyDown);

        // A row that was stored again may be another control now.
        if (_focusedBefore is not Visual before || TopLevel.GetTopLevel(before) is null || !_focusedBefore.Focus())
        {
            _window?.GetVisualDescendants().OfType<Control>().FirstOrDefault(control => control.Name == _fallback)?.Focus();
        }
    }

    private void OnButtonChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != InputElement.IsEffectivelyEnabledProperty || sender is not Control { IsEffectivelyEnabled: true } button || (button != _stop && button != _pressed))
        {
            return;
        }

        // Wherever else the user went in the meantime, the focus stays.
        var focused = _window?.FocusManager?.GetFocusedElement();
        if (focused is null || focused == _stop)
        {
            button.Focus();
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !e.Handled && _cancel() is { } cancel && cancel.CanExecute(null))
        {
            cancel.Execute(null);
            e.Handled = true;
        }
    }
}
