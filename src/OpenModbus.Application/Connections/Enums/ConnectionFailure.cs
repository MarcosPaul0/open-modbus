namespace OpenModbus.Application.Connections;

public enum ConnectionFailure
{
    HostNotFound,
    Refused,
    NetworkUnreachable,
    ConnectTimeout,
    ResponseTimeout,
    ClosedByServer,
    MalformedResponse,

    /// <summary>A gateway answered in place of the device, which it cannot reach.</summary>
    DeviceUnreachable,

    /// <summary>No serial port has that name.</summary>
    PortNotFound,

    /// <summary>Another program has the serial port.</summary>
    PortInUse,

    /// <summary>The user may not use the serial port.</summary>
    PortDenied,

    /// <summary>The serial port disappeared while it was open.</summary>
    PortLost,
    Cancelled,
    Other,
}
