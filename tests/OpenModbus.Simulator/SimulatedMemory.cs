namespace OpenModbus.Simulator;

/// <summary>The fixed data that the simulator serves.</summary>
public static class SimulatedMemory
{
    public const int Bits = 2_000;
    public const int Registers = 200;

    /// <summary>The value at an address, or null outside the served range.</summary>
    public static ushort? Read(byte function, int address) => function switch
    {
        1 when address < Bits => (ushort)(address % 2 == 0 ? 1 : 0),
        2 when address < Bits => (ushort)(address % 3 == 0 ? 1 : 0),
        3 when address < Registers => address switch { 0 => 4_660, 1 => 65_531, _ => (ushort)address },
        4 when address < Registers => (ushort)(1_000 + address),
        _ => null,
    };
}
