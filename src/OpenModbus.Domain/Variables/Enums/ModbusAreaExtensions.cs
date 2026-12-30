namespace OpenModbus.Domain.Variables;

public static class ModbusAreaExtensions
{
    public static bool IsBits(this ModbusArea area) => area is ModbusArea.Coils or ModbusArea.DiscreteInputs;
}
