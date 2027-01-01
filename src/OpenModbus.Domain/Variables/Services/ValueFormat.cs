using System.Globalization;

namespace OpenModbus.Domain.Variables;

/// <summary>How a value is written for the user, without its unit.</summary>
public static class ValueFormat
{
    // Every digit that a decimal may have, and no zero at the end.
    private const string AllDigits = "0.############################";

    /// <summary>The number that <see cref="Show"/> writes, which is another one only when it has a chosen number of decimals.</summary>
    /// <param name="display">How to write a number. Null for what is not one.</param>
    internal static VariableValue Rounded(VariableValue value, NumberDisplay? display) => (value, display?.Decimals) switch
    {
        (VariableValue.Exact(var number), { } decimals) => new VariableValue.Exact(Round(number, decimals)),
        (VariableValue.Approximate(var number), { } decimals) when Math.Abs(number) < 1 => new VariableValue.Exact(Round((decimal)number, decimals)),
        _ => value,
    };

    /// <param name="display">How to write a number. Null for what is not one.</param>
    /// <param name="numbers">The separator of the language in use.</param>
    public static string Show(VariableValue value, NumberDisplay? display, NumberFormatInfo numbers) => Rounded(value, display) switch
    {
        VariableValue.Exact(var number) when display?.Decimals is { } decimals => number.ToString($"F{decimals}", numbers),
        VariableValue.Exact(var number) when number == 0 || (double)Math.Abs(number) is >= VariableValue.Smallest and < VariableValue.TooLarge => number.ToString(AllDigits, numbers),
        VariableValue.Exact(var number) => Scientific((double)number, numbers),
        VariableValue.Approximate(var number) when display?.Decimals is { } decimals => number.ToString($"F{decimals}", numbers),
        VariableValue.Approximate(var number) => Scientific(number, numbers),
        VariableValue.NotFinite(var number) => double.IsNaN(number) ? "NaN" : number > 0 ? "∞" : "-∞",
        VariableValue.Characters(var text) => text,
        VariableValue.Flag(var isOn) => isOn ? "1" : "0",
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    private static decimal Round(decimal number, int decimals)
    {
        var rounded = Math.Round(number, decimals, MidpointRounding.AwayFromZero);

        // A zero that came from a small negative number would keep its sign.
        return rounded == 0 ? 0 : rounded;
    }

    private static string Scientific(double number, NumberFormatInfo numbers) => number.ToString("R", numbers);
}
