using System.Globalization;

namespace OpenModbus.Domain.Variables;

/// <summary>How a value is written for the user.</summary>
public static class ValueFormat
{
    // Every digit that a decimal may have, and no zero at the end.
    private const string AllDigits = "0.############################";

    /// <param name="numbers">The separator of the language in use.</param>
    public static string Show(VariableValue value, NumberFormatInfo numbers) => value switch
    {
        VariableValue.Exact(var number) => number.ToString(AllDigits, numbers),
        VariableValue.Approximate(var number) => number.ToString("R", numbers),
        VariableValue.NotFinite(var number) => double.IsNaN(number) ? "NaN" : number > 0 ? "∞" : "-∞",
        VariableValue.Characters(var text) => text,
        VariableValue.Flag(var isOn) => isOn ? "1" : "0",
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };
}
