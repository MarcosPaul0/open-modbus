namespace OpenModbus.Domain.Alerts;

/// <summary>What an alert is doing.</summary>
public enum AlertState
{
    Disabled,

    /// <summary>It has no result yet, or is true for less than its minimum time.</summary>
    Waiting,

    Normal,

    /// <summary>It triggered, and was not false since.</summary>
    Active,
}
