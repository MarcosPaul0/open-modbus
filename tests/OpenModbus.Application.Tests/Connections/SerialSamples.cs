using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Tests.Connections;

internal static class SerialSamples
{
    public static RtuSettings Settings(string port = "COM3", int unit = 1) => RtuSettings.Create(
        new(SerialPortName.Create(port).Value!, BaudRate.Create(19200).Value!, SerialParity.Even, StopBits.One),
        UnitId.Create(unit).Value!,
        ResponseTimeout.Create(1000).Value!).Value!;
}
