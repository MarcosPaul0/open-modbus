namespace OpenModbus.Domain.Variables;

/// <summary>The four kinds of data that a Modbus device serves.</summary>
public enum ModbusArea
{
    Coils,
    DiscreteInputs,
    HoldingRegisters,
    InputRegisters,
}
