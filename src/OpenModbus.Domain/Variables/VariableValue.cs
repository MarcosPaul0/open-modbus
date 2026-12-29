namespace OpenModbus.Domain.Variables;

/// <summary>What a variable was worth when it was read.</summary>
public abstract record VariableValue
{
    private VariableValue()
    {
    }

    public sealed record Exact(decimal Number) : VariableValue;
}
