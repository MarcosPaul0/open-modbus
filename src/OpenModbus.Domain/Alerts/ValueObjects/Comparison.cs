using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Alerts;

/// <summary>What is asked about a value, whatever the variable that gives it.</summary>
public abstract record Comparison(ComparisonKind Kind)
{
    /// <summary>The largest limit and hysteresis, so that both together are still a decimal.</summary>
    public const decimal Largest = 1E+27m;

    /// <summary>A comparison with one limit, or with two when it is about a range.</summary>
    /// <param name="low">The only limit, or the lower one.</param>
    /// <param name="high">The upper limit of a range. Any other comparison has none.</param>
    /// <param name="hysteresis">How far beyond a limit the value must go back before the condition ends.</param>
    public static Result<Comparison> Create(ComparisonKind kind, decimal? low, decimal? high, decimal? hysteresis)
    {
        if (!IsLimit(low) || (kind.HasRange() && !IsLimit(high)))
        {
            return InputError.LimitInvalid;
        }

        if (kind.HasRange() && low >= high)
        {
            return InputError.LimitsReversed;
        }

        return hysteresis is not (>= 0 and <= Largest) || (kind == ComparisonKind.Outside && hysteresis > (high - low) / 2)
            ? InputError.HysteresisInvalid
            : new OfNumber(kind, low!.Value, kind.HasRange() ? high : null, hysteresis.Value);
    }

    /// <summary>Whether it makes sense for the values of that interpretation.</summary>
    public abstract bool Suits(Interpretation interpretation);

    /// <param name="value">One that suits it.</param>
    /// <param name="wasTrue">Whether it was true for the value before this one.</param>
    internal abstract bool Evaluate(CurrentValue value, bool wasTrue);

    private static bool IsLimit(decimal? limit) => limit is >= -Largest and <= Largest;

    /// <summary>A comparison of a value that is true or false.</summary>
    public sealed record OfState(ComparisonKind Kind) : Comparison(Kind)
    {
        public override bool Suits(Interpretation interpretation) => interpretation is Interpretation.State or Interpretation.Bit;

        internal override bool Evaluate(CurrentValue value, bool wasTrue) =>
            value.Value is VariableValue.Flag(var isOn) && isOn == (Kind == ComparisonKind.ChangesToTrue);
    }

    /// <summary>Any value that is not the one before, of a state or of a number.</summary>
    public sealed record OfChange() : Comparison(ComparisonKind.AnyChange)
    {
        public override bool Suits(Interpretation interpretation) => interpretation is not Interpretation.Text;

        // Only who remembers the value before can tell a change, and that is the watch.
        internal override bool Evaluate(CurrentValue value, bool wasTrue) => false;
    }

    /// <summary>A comparison of a number. Only <see cref="Create"/> makes one.</summary>
    public sealed record OfNumber : Comparison
    {
        internal OfNumber(ComparisonKind kind, decimal low, decimal? high, decimal hysteresis)
            : base(kind) => (Low, High, Hysteresis) = (low, high, hysteresis);

        /// <summary>The only limit, or the lower one.</summary>
        public decimal Low { get; }

        /// <summary>The upper limit of a range, or null.</summary>
        public decimal? High { get; }

        public decimal Hysteresis { get; }

        public override bool Suits(Interpretation interpretation) => interpretation is Interpretation.Number;

        internal override bool Evaluate(CurrentValue value, bool wasTrue)
        {
            var slack = wasTrue ? Hysteresis : 0;
            var upper = High ?? Low;
            return value.Value is VariableValue.Exact or VariableValue.Approximate && Kind switch
            {
                ComparisonKind.Greater => Compare(value.Value, Low - slack) > 0,
                ComparisonKind.Less => Compare(value.Value, Low + slack) < 0,

                // What the user sees as equal is equal.
                ComparisonKind.Equal => IsBetween(ValueFormat.Rounded(value.Value, value.Display), Low - slack, Low + slack),
                ComparisonKind.Inside => IsBetween(value.Value, Low - slack, upper + slack),
                ComparisonKind.Outside => !IsBetween(value.Value, Low + slack, upper - slack),
                _ => throw new InvalidOperationException($"Not about a number: {Kind}"),
            };
        }

        private static bool IsBetween(VariableValue value, decimal low, decimal high) => Compare(value, low) >= 0 && Compare(value, high) <= 0;

        /// <returns>Less than 0, 0 or more than 0 for a number below, at or above the limit.</returns>
        private static int Compare(VariableValue value, decimal limit) =>
            value is VariableValue.Exact(var exact) ? exact.CompareTo(limit) : ((VariableValue.Approximate)value).Number.CompareTo((double)limit);
    }
}
