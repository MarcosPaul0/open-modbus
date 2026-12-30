namespace OpenModbus.Domain.Variables;

public sealed record VariableId(Guid Value)
{
    public static VariableId New() => new(Guid.NewGuid());
}
