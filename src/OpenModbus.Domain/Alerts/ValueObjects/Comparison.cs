using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Alerts;

/// <summary>What is asked about a value, whatever the variable that gives it.</summary>
public abstract record Comparison(ComparisonKind Kind)
{
    /// <summary>Whether it makes sense for the values of that interpretation.</summary>
    public abstract bool Suits(Interpretation interpretation);

    /// <param name="value">One that suits it.</param>
    internal abstract bool Evaluate(CurrentValue value);

    /// <summary>A comparison of a value that is true or false.</summary>
    public sealed record OfState(ComparisonKind Kind) : Comparison(Kind)
    {
        public override bool Suits(Interpretation interpretation) => interpretation is Interpretation.State or Interpretation.Bit;

        internal override bool Evaluate(CurrentValue value) => value.Value is VariableValue.Flag(var isOn) && isOn == (Kind == ComparisonKind.ChangesToTrue);
    }
}
