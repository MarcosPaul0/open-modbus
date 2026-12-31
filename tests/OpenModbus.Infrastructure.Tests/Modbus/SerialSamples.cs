using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Infrastructure.Tests.Modbus;

internal static class SerialSamples
{
    public static RtuSettings Settings(string port = "COM3", int speed = 19200, SerialParity parity = SerialParity.Even) => RtuSettings.Create(
        new(SerialPortName.Create(port).Value!, BaudRate.Create(speed).Value!, parity, StopBits.One),
        UnitId.Create(1).Value!,
        ResponseTimeout.Create(1000).Value!).Value!;

    public static ReadRange Range(ModbusArea area, int start, int quantity) =>
        ReadRange.Create(area, ModbusAddress.Create(start, AddressBase.Zero).Value!, quantity).Value!;
}
