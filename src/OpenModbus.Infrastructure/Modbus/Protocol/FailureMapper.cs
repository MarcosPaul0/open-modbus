using System.Net.Sockets;
using FluentModbus;
using OpenModbus.Application.Connections;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>Turns what the libraries throw into the outcomes that the application knows.</summary>
internal static class FailureMapper
{
    public static ConnectionFailure FromConnect(Exception error, Deadline deadline) =>
        FromEnd(deadline, ConnectionFailure.ConnectTimeout)
        ?? FromSocket(error, ConnectionFailure.ConnectTimeout)
        ?? ConnectionFailure.Other;

    public static ReadOutcome FromRead(Exception error, Deadline deadline)
    {
        if (FromEnd(deadline, ConnectionFailure.ResponseTimeout) is { } end)
        {
            return new ReadOutcome.Failed(end);
        }

        return error switch
        {
            DeviceRefusedException refusal => new ReadOutcome.DeviceException(refusal.Code),
            MalformedResponseException or ModbusException => new ReadOutcome.Failed(ConnectionFailure.MalformedResponse),
            _ => new ReadOutcome.Failed(FromSocket(error, ConnectionFailure.ResponseTimeout) ?? ConnectionFailure.ClosedByServer),
        };
    }

    // An operation that was stopped may fail in many ways, so the reason for the stop comes before the error.
    private static ConnectionFailure? FromEnd(Deadline deadline, ConnectionFailure timeout) =>
        deadline.IsCancelledByUser ? ConnectionFailure.Cancelled
        : deadline.HasExpired ? timeout
        : null;

    // A network stream wraps the socket error in an IOException.
    private static ConnectionFailure? FromSocket(Exception error, ConnectionFailure timeout) =>
        (error as SocketException ?? error.InnerException as SocketException)?.SocketErrorCode switch
        {
            null => null,
            SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain => ConnectionFailure.HostNotFound,
            SocketError.ConnectionRefused => ConnectionFailure.Refused,
            SocketError.NetworkUnreachable or SocketError.HostUnreachable => ConnectionFailure.NetworkUnreachable,
            SocketError.TimedOut => timeout,
            SocketError.ConnectionReset or SocketError.ConnectionAborted or SocketError.Shutdown => ConnectionFailure.ClosedByServer,
            _ => ConnectionFailure.Other,
        };
}
