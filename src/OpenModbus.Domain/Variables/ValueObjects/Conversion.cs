namespace OpenModbus.Domain.Variables;

/// <summary>What turns the number of the device into the one of the process: scale times it, plus offset.</summary>
public sealed record Conversion
{
    public const decimal Max = 1_000_000_000;

    /// <summary>What a decimal typed by the user may have after the separator.</summary>
    public const int MaxDecimals = 10;

    private Conversion(decimal scale, decimal offset) => (Scale, Offset) = (scale, offset);

    /// <summary>Leaves every number as it is.</summary>
    public static Conversion None { get; } = new(1, 0);

    public decimal Scale { get; }

    public decimal Offset { get; }

    public static Result<Conversion> Create(decimal? scale, decimal? offset) =>
        scale is not { } factor || factor == 0 || !IsAccepted(factor) ? InputError.ScaleInvalid
            : offset is not { } added || !IsAccepted(added) ? InputError.OffsetInvalid
                : new Conversion(factor, added);

    public VariableValue Apply(VariableValue read) => read switch
    {
        _ when this == None => read,
        VariableValue.Exact(var number) => Apply(number),
        VariableValue.Approximate(var number) => Apply(number),
        _ => read,
    };

    private VariableValue Apply(decimal number)
    {
        try
        {
            return new VariableValue.Exact((number * Scale) + Offset);
        }
        catch (OverflowException)
        {
            return Apply((double)number);
        }
    }

    private VariableValue Apply(double number) => VariableValue.Of((number * (double)Scale) + (double)Offset);

    private static bool IsAccepted(decimal number) => Math.Abs(number) <= Max && decimal.Round(number, MaxDecimals) == number;
}
