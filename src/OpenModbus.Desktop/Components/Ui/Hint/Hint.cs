using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace OpenModbus.Desktop.Components.Ui;

/// <summary>A drawing that says what it means to the pointer, to whoever reaches it with the keyboard and to a screen reader.</summary>
internal sealed class Hint : ContentControl
{
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<Hint, string?>(nameof(Text));

    static Hint() => FocusableProperty.OverrideDefaultValue<Hint>(true);

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
        {
            ToolTip.SetTip(this, Text);
            AutomationProperties.SetName(this, Text);
        }
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        ToolTip.SetIsOpen(this, e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional);
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        ToolTip.SetIsOpen(this, false);
    }
}
