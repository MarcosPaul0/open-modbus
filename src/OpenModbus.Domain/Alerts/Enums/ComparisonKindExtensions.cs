namespace OpenModbus.Domain.Alerts;

public static class ComparisonKindExtensions
{
    /// <summary>Whether it compares numbers, with a limit and a hysteresis.</summary>
    public static bool IsOfNumber(this ComparisonKind kind) =>
        kind is ComparisonKind.Greater or ComparisonKind.Less or ComparisonKind.Equal or ComparisonKind.Inside or ComparisonKind.Outside;

    /// <summary>Whether it has two limits.</summary>
    public static bool HasRange(this ComparisonKind kind) => kind is ComparisonKind.Inside or ComparisonKind.Outside;
}
