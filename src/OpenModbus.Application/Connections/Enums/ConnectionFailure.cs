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
    Cancelled,
    Other,
}
