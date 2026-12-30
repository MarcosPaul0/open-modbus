using System.Globalization;
using OpenModbus.Domain;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Reading;

/// <summary>Finds and sorts the variables that the user asked to see.</summary>
public static class VariableSelection
{
    public static IReadOnlyList<Variable> Select(IEnumerable<Variable> variables, Func<VariableId, VariableStatus> statusOf, VariableFilter filter)
    {
        var search = SearchKey.Of(filter.Search);
        var found = variables.Where(variable => Has(variable, search) && IsIn(filter.State, variable, statusOf));
        var sorted = filter.Order == VariableOrder.Address
            ? found.OrderBy(variable => variable.Range.Area).ThenBy(variable => variable.Range.Start.Value).ThenBy(variable => variable.Name.Key, StringComparer.Ordinal)
            : found.OrderBy(variable => variable.Name.Key, StringComparer.Ordinal);
        return filter.IsDescending ? [.. sorted.Reverse()] : [.. sorted];
    }

    private static bool Has(Variable variable, string search) =>
        search.Length == 0
        || SearchKey.Of(variable.Name.Value).Contains(search, StringComparison.Ordinal)
        || SearchKey.Of(variable.Description.Value).Contains(search, StringComparison.Ordinal)
        || variable.Range.Start.ToEntered(variable.Base).ToString(CultureInfo.InvariantCulture).Contains(search, StringComparison.Ordinal);

    private static bool IsIn(VariableState state, Variable variable, Func<VariableId, VariableStatus> statusOf) => state switch
    {
        VariableState.All => true,
        _ when !variable.IsObserved => false,
        VariableState.WithProblem => statusOf(variable.Id) is { IsPaused: false, Reading: VariableReading.Refused or VariableReading.Value { IsStale: true } },
        VariableState.Paused => statusOf(variable.Id).IsPaused,
        _ => true,
    };
}
