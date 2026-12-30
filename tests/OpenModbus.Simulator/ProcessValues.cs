using System.Text;

namespace OpenModbus.Simulator;

/// <summary>Holding registers that hold what real devices do: floats in every order, a text, large numbers and a value that changes.</summary>
public static class ProcessValues
{
    public const int Floats = 300;
    public const int Text = 310;
    public const int LargestSigned = 320;
    public const int LargestUnsigned = 324;
    public const int Counter = 330;
    public const int Total = 400;

    private const byte HoldingRegisters = 3;

    /// <summary>Serves everything but the counter.</summary>
    public static void Serve(SimulatedServer server)
    {
        // 123.456 in the orders ABCD, CDAB, BADC and DCBA.
        server.Set(HoldingRegisters, Floats, 0x42F6, 0xE979, 0xE979, 0x42F6, 0xF642, 0x79E9, 0x79E9, 0xF642);
        server.Set(HoldingRegisters, Text, [.. Encoding.ASCII.GetBytes("BOILER-01\0").Chunk(2).Select(pair => (ushort)((pair[0] << 8) | pair[1]))]);
        server.Set(HoldingRegisters, LargestSigned, 0x7FFF, 0xFFFF, 0xFFFF, 0xFFFF);
        server.Set(HoldingRegisters, LargestUnsigned, 0xFFFF, 0xFFFF, 0xFFFF, 0xFFFF);
        server.Set(HoldingRegisters, Counter, 0);

        // 70000 as an integer of 32 bits.
        server.Set(HoldingRegisters, Total, 0x0001, 0x1170);
    }

    /// <summary>Adds 1 to the counter every second, until the program ends.</summary>
    public static async Task CountAsync(SimulatedServer server)
    {
        using var second = new PeriodicTimer(TimeSpan.FromSeconds(1));
        for (ushort count = 1; await second.WaitForNextTickAsync(); count++)
        {
            server.Set(HoldingRegisters, Counter, count);
        }
    }
}
