using Avalonia;
using Avalonia.Controls;

namespace OpenModbus.Desktop.Components.Ui;

/// <summary>A label above any input control.</summary>
internal sealed class Field : ContentControl
{
    public static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<Field, string?>(nameof(Label));

    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }
}
