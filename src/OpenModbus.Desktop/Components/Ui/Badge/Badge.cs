using Avalonia;
using Avalonia.Controls.Primitives;

namespace OpenModbus.Desktop.Components.Ui;

/// <summary>A short state, highlighted when it is the active one.</summary>
internal sealed class Badge : TemplatedControl
{
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<Badge, string?>(nameof(Text));
    public static readonly StyledProperty<bool> IsHighlightedProperty = AvaloniaProperty.Register<Badge, bool>(nameof(IsHighlighted));

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool IsHighlighted
    {
        get => GetValue(IsHighlightedProperty);
        set => SetValue(IsHighlightedProperty, value);
    }
}
