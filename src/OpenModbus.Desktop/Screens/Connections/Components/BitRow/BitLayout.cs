using Avalonia.Data.Converters;

namespace OpenModbus.Desktop.Screens.Connections.Components;

/// <summary>What the header and the cells of the bits share, so that they stay aligned.</summary>
internal static class BitLayout
{
    public static IReadOnlyList<int> Numbers { get; } = [.. Enumerable.Range(0, 16).Select(index => 15 - index)];

    /// <summary>A gap follows every fourth bit, except the last.</summary>
    public static FuncValueConverter<int, bool> IsGroupEnd { get; } = new(number => number % 4 == 0 && number != 0);

    public static FuncValueConverter<bool, string> Digit { get; } = new(isActive => isActive ? "1" : "0");
}
