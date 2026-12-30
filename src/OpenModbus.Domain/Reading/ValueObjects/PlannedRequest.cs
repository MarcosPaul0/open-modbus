using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Reading;

/// <summary>One request and the variables that it serves.</summary>
public sealed record PlannedRequest
{
    /// <param name="variables">At least one, of the same area, by start and then by quantity. Together they fit in a request.</param>
    internal PlannedRequest(IReadOnlyList<Variable> variables)
    {
        var first = variables[0].Range;
        var end = variables.Max(variable => variable.Range.Start.Value + variable.Range.Quantity);
        Range = ReadRange.Create(first.Area, first.Start, end - first.Start.Value).Value!;
        Variables = variables;
    }

    /// <summary>Every address of the variables, and the ones between them.</summary>
    public ReadRange Range { get; }

    public IReadOnlyList<Variable> Variables { get; }

    /// <summary>The addresses of one variable out of the answer.</summary>
    public IReadOnlyList<ushort> ItemsOf(Variable variable, IReadOnlyList<ushort> answer) =>
        [.. answer.Skip(variable.Range.Start.Value - Range.Start.Value).Take(variable.Range.Quantity)];

    /// <summary>Two requests for the same variables, or null when all of them ask for the same addresses.</summary>
    public (PlannedRequest Left, PlannedRequest Right)? Halves()
    {
        var ranges = Variables.Select(variable => variable.Range).Distinct().ToList();
        if (ranges.Count == 1)
        {
            return null;
        }

        var middle = Variables.TakeWhile(variable => variable.Range != ranges[ranges.Count / 2]).Count();
        return (new([.. Variables.Take(middle)]), new([.. Variables.Skip(middle)]));
    }
}
