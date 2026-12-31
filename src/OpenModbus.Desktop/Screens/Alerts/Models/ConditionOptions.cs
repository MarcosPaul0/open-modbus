using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What the form of an alert offers.</summary>
internal static class ConditionOptions
{
    private static readonly ComparisonKind[] _ofState = [ComparisonKind.ChangesToTrue, ComparisonKind.ChangesToFalse];

    private static readonly ComparisonKind[] _ofNumber = [ComparisonKind.Greater, ComparisonKind.Less, ComparisonKind.Equal, ComparisonKind.Inside, ComparisonKind.Outside];

    /// <summary>The variables that a condition can compare.</summary>
    public static IReadOnlyList<Variable> Comparable(IEnumerable<Variable> variables) => [.. variables.Where(variable => For(variable.Interpretation).Count > 0)];

    /// <summary>The comparisons that make sense for the values of an interpretation.</summary>
    public static IReadOnlyList<ComparisonKind> For(Interpretation interpretation) => interpretation switch
    {
        Interpretation.State or Interpretation.Bit => _ofState,
        Interpretation.Number => _ofNumber,
        _ => [],
    };
}
