namespace OpenModbus.Domain.Alerts;

/// <summary>What a condition asks about the value of its variable.</summary>
public enum ComparisonKind
{
    /// <summary>True while the value is.</summary>
    ChangesToTrue,

    /// <summary>True while the value is false.</summary>
    ChangesToFalse,

    Greater,
    Less,
    Equal,

    /// <summary>Between two limits, which belong to the range.</summary>
    Inside,
    Outside,
}
