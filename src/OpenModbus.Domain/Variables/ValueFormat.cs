using System.Globalization;

namespace OpenModbus.Domain.Variables;

/// <summary>How a value is written for the user, without its unit.</summary>
public static class ValueFormat
{
    // Every digit that a decimal may have, and no zero at the end.
    private const string AllDigits = "0.############################";

    /// <param name="display">How to write a number. Null for what is not one.</param>
    /// <param name="numbers">The separator of the language in use.</param>
    public static string Show(VariableValue value, NumberDisplay? display, NumberFormatInfo numbers) => value switch
    {
        VariableValue.Exact(var number) when display?.Decimals is { } decimals => Round(number, decimals, numbers),
        VariableValue.Exact(var number) when number == 0 || (double)Math.Abs(number) is >= VariableValue.Smallest and < VariableValue.TooLarge => number.ToString(AllDigits, numbers),
        VariableValue.Exact(var number) => Scientific((double)number, numbers),
        VariableValue.Approximate(var number) when display?.Decimals is { } decimals => Round(number, decimals, numbers),
        VariableValue.Approximate(var number) => Scientific(number, numbers),
        VariableValue.NotFinite(var number) => double.IsNaN(number) ? "NaN" : number > 0 ? "∞" : "-∞",
        VariableValue.Characters(var text) => text,
        VariableValue.Flag(var isOn) => isOn ? "1" : "0",
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    private static string Round(double number, int decimals, NumberFormatInfo numbers) =>
        Math.Abs(number) < 1
            ? Round((decimal)number, decimals, numbers)
            : number.ToString($"F{decimals}", numbers);

    private static string Round(decimal number, int decimals, NumberFormatInfo numbers)
    {
        var rounded = Math.Round(number, decimals, MidpointRounding.AwayFromZero);

        // A zero that came from a small negative number would keep its sign.
        return (rounded == 0 ? 0 : rounded).ToString($"F{decimals}", numbers);
    }

    private static string Scientific(double number, NumberFormatInfo numbers) => number.ToString("R", numbers);
}
