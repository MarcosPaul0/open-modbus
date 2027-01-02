using System.Text;

namespace OpenModbus.Simulator;

/// <summary>Holding registers that hold what real devices do: floats in every order, a text, large numbers and values that change. One coil changes too.</summary>
public static class ProcessValues
{
    public const int Floats = 300;
    public const int Text = 310;
    public const int LargestSigned = 320;
    public const int LargestUnsigned = 324;
    public const int Counter = 330;
    public const int Temperature = 340;
    public const int Total = 400;

    /// <summary>The coil that changes.</summary>
    public const int Alarm = 100;

    private const byte Coils = 1;
    private const byte HoldingRegisters = 3;

    /// <summary>Serves everything as it is at the start.</summary>
    public static void Serve(SimulatedDevice device)
    {
        // 123.456 in the orders ABCD, CDAB, BADC and DCBA.
        device.Set(HoldingRegisters, Floats, 0x42F6, 0xE979, 0xE979, 0x42F6, 0xF642, 0x79E9, 0x79E9, 0xF642);
        device.Set(HoldingRegisters, Text, [.. Encoding.ASCII.GetBytes("BOILER-01\0").Chunk(2).Select(pair => (ushort)((pair[0] << 8) | pair[1]))]);
        device.Set(HoldingRegisters, LargestSigned, 0x7FFF, 0xFFFF, 0xFFFF, 0xFFFF);
        device.Set(HoldingRegisters, LargestUnsigned, 0xFFFF, 0xFFFF, 0xFFFF, 0xFFFF);
        Set(device, second: 0);

        // 70000 as an integer of 32 bits.
        device.Set(HoldingRegisters, Total, 0x0001, 0x1170);
    }

    /// <summary>
    /// The values that change, some seconds after the start: the counter adds 1 every second, the temperature
    /// goes from 75 to 85 and back in 20 s, and the coil changes every 10 s.
    /// </summary>
    public static (ushort Counter, ushort Temperature, ushort Alarm) At(int second) =>
        ((ushort)second, (ushort)(75 + Math.Abs(10 - ((second + 10) % 20))), (ushort)(second / 10 % 2));

    private static void Set(SimulatedDevice device, int second)
    {
        var (counter, temperature, alarm) = At(second);
        device.Set(HoldingRegisters, Counter, counter);
        device.Set(HoldingRegisters, Temperature, temperature);
        device.Set(Coils, Alarm, alarm);
    }

    /// <summary>Changes the values every second, until the program ends.</summary>
    public static async Task RunAsync(SimulatedDevice device)
    {
        using var second = new PeriodicTimer(TimeSpan.FromSeconds(1));
        for (var passed = 1; await second.WaitForNextTickAsync(); passed++)
        {
            Set(device, passed);
        }
    }
}
