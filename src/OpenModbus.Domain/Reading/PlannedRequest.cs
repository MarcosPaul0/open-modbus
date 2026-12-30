using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Reading;

/// <summary>One request and the variables that it serves.</summary>
/// <param name="Range">Every address of the variables, and the ones between them.</param>
public sealed record PlannedRequest(ReadRange Range, IReadOnlyList<Variable> Variables)
{
    /// <summary>The addresses of one variable out of the answer.</summary>
    public IReadOnlyList<ushort> ItemsOf(Variable variable, IReadOnlyList<ushort> answer) =>
        [.. answer.Skip(variable.Range.Start.Value - Range.Start.Value).Take(variable.Range.Quantity)];
}
