namespace OpenModbus.Infrastructure.Modbus;

/// <summary>The check at the end of every RTU frame, which goes with the low byte first.</summary>
internal static class Crc16
{
    public const int Length = 2;

    private const ushort Polynomial = 0xA001;

    public static ushort Of(ReadOnlySpan<byte> bytes)
    {
        ushort crc = 0xFFFF;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (ushort)((crc & 1) == 0 ? crc >> 1 : (crc >> 1) ^ Polynomial);
            }
        }

        return crc;
    }
}
