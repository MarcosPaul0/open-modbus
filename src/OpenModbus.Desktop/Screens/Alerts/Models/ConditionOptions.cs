using OpenModbus.Desktop.Localization;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Screens.Alerts;

/// <summary>What the form of an alert offers.</summary>
internal static class ConditionOptions
{
    private static readonly ComparisonKind[] _ofState = [ComparisonKind.ChangesToTrue, ComparisonKind.ChangesToFalse];

    private static readonly ComparisonKind[] _ofNumber = [ComparisonKind.Greater, ComparisonKind.Less, ComparisonKind.Equal, ComparisonKind.Inside, ComparisonKind.Outside];

    public static IReadOnlyList<LocalizedOption<Joining>> Joinings(Localizer localizer) =>
        [.. Enum.GetValues<Joining>().Select(joining => new LocalizedOption<Joining>(joining, localizer, texts => texts.JoiningName(joining)))];

    /// <summary>The variables that a condition can compare.</summary>
    public static IReadOnlyList<Variable> Comparable(IEnumerable<Variable> variables) => [.. variables.Where(variable => For(variable.Interpretation, isAlone: true).Count > 0)];

    /// <summary>The comparisons that make sense for the values of an interpretation.</summary>
    /// <param name="isAlone">Whether the alert has no other condition, which a change needs.</param>
    public static IReadOnlyList<ComparisonKind> For(Interpretation interpretation, bool isAlone) => interpretation switch
    {
        Interpretation.State or Interpretation.Bit => WithChange(_ofState, isAlone),
        Interpretation.Number => WithChange(_ofNumber, isAlone),
        _ => [],
    };

    private static ComparisonKind[] WithChange(ComparisonKind[] kinds, bool isAlone) => isAlone ? [.. kinds, ComparisonKind.AnyChange] : kinds;
}
