namespace OpenModbus.Domain.Variables;

/// <summary>How a number is written. It changes nothing about its value.</summary>
public sealed record NumberDisplay
{
    public const int MaxDecimals = 10;
    public const int MaxUnitLength = 20;

    private NumberDisplay(int? decimals, string unit) => (Decimals, Unit) = (decimals, unit);

    /// <summary>Every digit that the number has, and no unit.</summary>
    public static NumberDisplay Plain { get; } = new(null, "");

    /// <summary>How many decimals are always shown, or null to show the ones that the number has.</summary>
    public int? Decimals { get; }

    /// <summary>What follows the number. It may be empty.</summary>
    public string Unit { get; }

    public static Result<NumberDisplay> Create(int? decimals, string? unit)
    {
        var text = NameRules.Normalize(unit);
        return decimals is < 0 or > MaxDecimals ? InputError.DecimalsOutOfRange
            : text.Length > MaxUnitLength ? InputError.UnitTooLong
                : new NumberDisplay(decimals, text);
    }
}
