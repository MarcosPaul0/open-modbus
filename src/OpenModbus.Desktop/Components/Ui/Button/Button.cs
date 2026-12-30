using Avalonia;

namespace OpenModbus.Desktop.Components.Ui;

internal sealed class Button : Avalonia.Controls.Button
{
    public static readonly StyledProperty<ButtonVariant> VariantProperty =
        AvaloniaProperty.Register<Button, ButtonVariant>(nameof(Variant));

    public Button() => ApplyVariant();

    public ButtonVariant Variant
    {
        get => GetValue(VariantProperty);
        set => SetValue(VariantProperty, value);
    }

    // The theme styles the native button by its type.
    protected override Type StyleKeyOverride => typeof(Avalonia.Controls.Button);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == VariantProperty)
        {
            ApplyVariant();
        }
    }

    private void ApplyVariant()
    {
        Classes.Set("accent", Variant == ButtonVariant.Default);
        Classes.Set("outline", Variant is ButtonVariant.Outline or ButtonVariant.Destructive);
        Classes.Set("destructive", Variant == ButtonVariant.Destructive);
        Classes.Set("header", Variant == ButtonVariant.Header);
    }
}
