namespace OpenModbus.Application.Alerts;

/// <summary>Whether something that triggered calls the user. It is in the list of the session in any case.</summary>
public enum Delivery
{
    Notified,

    /// <summary>The user silenced the alert.</summary>
    Silenced,

    /// <summary>The last notification of the same alert is too recent, and this one is not made up for later.</summary>
    TooSoon,
}
