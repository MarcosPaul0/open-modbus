using Avalonia;
using Avalonia.Controls;

namespace OpenModbus.Desktop.Components.Ui;

/// <summary>A question or a form over the whole window. Its content ends with the row of answers.</summary>
internal sealed class Dialog : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<Dialog, string?>(nameof(Title));

    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<Dialog, string?>(nameof(Text));

    public static readonly StyledProperty<double> CardWidthProperty = AvaloniaProperty.Register<Dialog, double>(nameof(CardWidth), 440);

    /// <summary>The width of what is over the window, and not of what covers it.</summary>
    public double CardWidth
    {
        get => GetValue(CardWidthProperty);
        set => SetValue(CardWidthProperty, value);
    }

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
}
