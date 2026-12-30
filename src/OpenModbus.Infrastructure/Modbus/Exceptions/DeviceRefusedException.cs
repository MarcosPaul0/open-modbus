namespace OpenModbus.Infrastructure.Modbus;

/// <summary>The device answered with a Modbus exception.</summary>
internal sealed class DeviceRefusedException(byte code) : Exception
{
    public byte Code { get; } = code;
}
