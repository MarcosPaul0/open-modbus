using System.Globalization;

namespace OpenModbus.Domain.Variables;

/// <summary>What a variable was worth when it was read.</summary>
public abstract record VariableValue
{
    /// <summary>The first absolute value that is too large to be calculated in decimal.</summary>
    internal const double TooLarge = 1E+28;

    /// <summary>The smallest absolute value, other than 0, that keeps its digits in decimal.</summary>
    internal const double Smallest = 1E-10;

    private VariableValue()
    {
    }

    /// <param name="number">Written with the digits that tell it from its neighbors, and no more.</param>
    internal static VariableValue Of(float number) => float.IsFinite(number) ? OfShortest(number.ToString("R", CultureInfo.InvariantCulture)) : new NotFinite(number);

    internal static VariableValue Of(double number) => double.IsFinite(number) ? OfShortest(number.ToString("R", CultureInfo.InvariantCulture)) : new NotFinite(number);

    // Going through the text keeps 123.456 as it is, where a conversion of the bits would give 123.45600128173828.
    private static VariableValue OfShortest(string text)
    {
        var number = double.Parse(text, CultureInfo.InvariantCulture);
        return number == 0 || Math.Abs(number) is >= Smallest and < TooLarge
            ? new Exact(number == 0 ? 0 : decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture))
            : new Approximate(number);
    }

    public sealed record Exact(decimal Number) : VariableValue;

    /// <summary>A number outside the range where a decimal keeps its digits.</summary>
    public sealed record Approximate(double Number) : VariableValue;

    /// <summary>What a float has in place of a number: NaN or one of the infinities.</summary>
    public sealed record NotFinite(double Number) : VariableValue;

    public sealed record Characters(string Text) : VariableValue;

    public sealed record Flag(bool IsOn) : VariableValue;
}
