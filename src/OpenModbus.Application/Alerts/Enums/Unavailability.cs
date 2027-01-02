namespace OpenModbus.Application.Alerts;

/// <summary>Why a variable has no current value for the alerts.</summary>
public enum Unavailability
{
    NotObserved,
    Paused,

    /// <summary>It was not answered yet.</summary>
    Waiting,

    OutOfDate,

    /// <summary>The device answers with a Modbus exception.</summary>
    Refused,
}
