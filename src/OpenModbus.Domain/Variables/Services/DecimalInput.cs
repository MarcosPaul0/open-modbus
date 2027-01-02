using System.Globalization;
using System.Text.RegularExpressions;

namespace OpenModbus.Domain.Variables;

/// <summary>A decimal number as the user types it, with the separator of any language.</summary>
public static partial class DecimalInput
{
    /// <returns>The number, or null when the text is not one or has more than 10 decimals.</returns>
    public static decimal? Parse(string? entered) =>
        entered is not null
        && Accepted().IsMatch(entered.Trim())
        && decimal.TryParse(entered.Trim().Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;

    [GeneratedRegex(@"\A[+-]?([0-9]+|[0-9]*[.,][0-9]{1,10})\z")]
    private static partial Regex Accepted();
}
