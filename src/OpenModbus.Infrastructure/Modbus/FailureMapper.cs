using FluentModbus;
using OpenModbus.Application.Connections;

namespace OpenModbus.Infrastructure.Modbus;

/// <summary>Turns what the libraries throw into the outcomes that the application knows.</summary>
internal static class FailureMapper
{
    // FluentModbus marks its own complaints about a response with this code, which a device may also send.
    private const int LibraryCode = 255;

    public static ReadOutcome FromRead(Exception error) => error switch
    {
        ModbusException modbus when IsLibraryComplaint(modbus) => new ReadOutcome.Failed(ConnectionFailure.MalformedResponse),
        ModbusException modbus => new ReadOutcome.DeviceException((byte)modbus.ExceptionCode),
        _ => new ReadOutcome.Failed(ConnectionFailure.Other),
    };

    // Only the message tells them apart: an exception that came from the device is "Unknown 255 Modbus error received."
    private static bool IsLibraryComplaint(ModbusException error) =>
        (int)error.ExceptionCode == LibraryCode && !error.Message.StartsWith("Unknown 255", StringComparison.Ordinal);
}
