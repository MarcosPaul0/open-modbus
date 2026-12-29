namespace OpenModbus.Domain.Variables;

/// <summary>How the registers of a variable become its value.</summary>
public abstract record Interpretation
{
    private Interpretation()
    {
    }

    /// <summary>How many addresses the value takes.</summary>
    public abstract int Quantity { get; }

    /// <param name="read">One item per address, as the device sent them.</param>
    public abstract VariableValue Decode(IReadOnlyList<ushort> read);

    public sealed record Number(NumberType Type) : Interpretation
    {
        public override int Quantity => 1;

        public override VariableValue Decode(IReadOnlyList<ushort> read) => new VariableValue.Exact(read[0]);
    }
}
