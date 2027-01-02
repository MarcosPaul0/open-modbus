using Avalonia;
using Avalonia.Controls.Primitives;

namespace OpenModbus.Desktop.Components.Ui;

/// <summary>A short state, told by a text, an icon and a color.</summary>
internal sealed class Badge : TemplatedControl
{
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<Badge, string?>(nameof(Text));
    public static readonly StyledProperty<BadgeTone> ToneProperty = AvaloniaProperty.Register<Badge, BadgeTone>(nameof(Tone));
    public static readonly StyledProperty<bool> IsBusyProperty = AvaloniaProperty.Register<Badge, bool>(nameof(IsBusy));

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public BadgeTone Tone
    {
        get => GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    /// <summary>Whether something is going on, which the icon shows by turning.</summary>
    public bool IsBusy
    {
        get => GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }
}
