using OpenModbus.Domain.Variables;

namespace OpenModbus.Domain.Reading;

/// <summary>Turns variables into few requests. Each variable is whole in exactly one of them.</summary>
public static class ReadPlan
{
    public static IReadOnlyList<PlannedRequest> Build(IReadOnlyList<Variable> variables, Grouping grouping)
    {
        if (!grouping.IsOn)
        {
            return [.. variables.Select(variable => new PlannedRequest(variable.Range, [variable]))];
        }

        List<PlannedRequest> requests = [];
        List<Variable> group = [];
        var end = 0;
        foreach (var variable in variables.OrderBy(variable => variable.Range.Area).ThenBy(variable => variable.Range.Start.Value).ThenBy(variable => variable.Range.Quantity))
        {
            var range = variable.Range;
            var joinedEnd = Math.Max(end, EndOf(range));
            var joins = group.Count > 0
                && group[0].Range.Area == range.Area
                && range.Start.Value - end <= grouping.LargestGap
                && joinedEnd - group[0].Range.Start.Value <= grouping.LimitOf(range.Area);
            if (!joins)
            {
                Close();
                joinedEnd = EndOf(range);
            }

            group.Add(variable);
            end = joinedEnd;
        }

        Close();
        return requests;

        void Close()
        {
            if (group.Count > 0)
            {
                requests.Add(new(RangeOf(group[0].Range, end), [.. group]));
                group.Clear();
            }
        }
    }

    /// <summary>The address after the last one.</summary>
    private static int EndOf(ReadRange range) => range.Start.Value + range.Quantity;

    private static ReadRange RangeOf(ReadRange first, int end) => ReadRange.Create(first.Area, first.Start, end - first.Start.Value).Value!;
}
