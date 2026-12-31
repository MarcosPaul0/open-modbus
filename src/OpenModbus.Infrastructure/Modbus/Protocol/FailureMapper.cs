using FluentModbus;
using OpenModbus.Application.Connections;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>Turns what the libraries throw into the outcomes that the application knows.</summary>
internal static class FailureMapper
{
    /// <returns>Null when nobody expects the error.</returns>
    public static ConnectionFailure? FromConnect(Exception error, Deadline deadline, ITransportFactory transport) =>
        error is OperationCanceledException || transport.FailureOf(error, isOpening: true) is not null
            ? FromEnd(deadline, ConnectionFailure.ConnectTimeout) ?? transport.FailureOf(error, isOpening: true) ?? ConnectionFailure.Other
            : null;

    /// <returns>Null when nobody expects the error.</returns>
    public static ReadOutcome? FromRead(Exception error, Deadline deadline, ITransportFactory transport)
    {
        ReadOutcome? outcome = error switch
        {
            DeviceRefusedException refusal => new ReadOutcome.DeviceException(refusal.Code),
            MalformedResponseException or ModbusException => new ReadOutcome.Failed(ConnectionFailure.MalformedResponse),
            OperationCanceledException => new ReadOutcome.Failed(ConnectionFailure.Other),
            _ => transport.FailureOf(error, isOpening: false) is { } failure ? new ReadOutcome.Failed(failure) : null,
        };
        return outcome is not null && FromEnd(deadline, ConnectionFailure.ResponseTimeout) is { } end ? new ReadOutcome.Failed(end) : outcome;
    }

    // An operation that was stopped may fail in many ways, so the reason for the stop comes before the error.
    private static ConnectionFailure? FromEnd(Deadline deadline, ConnectionFailure timeout) =>
        deadline.IsCancelledByUser ? ConnectionFailure.Cancelled
        : deadline.HasExpired ? timeout
        : null;
}
