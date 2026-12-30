namespace OpenModbus.Domain.Variables;

/// <summary>An address as the protocol carries it, always in base 0.</summary>
public sealed record ModbusAddress
{
    public const int Max = 65_535;

    private ModbusAddress(int value) => Value = value;

    public int Value { get; }

    public static Result<ModbusAddress> Create(int entered, AddressBase addressBase) =>
        entered < (int)addressBase || entered > Max + (int)addressBase
            ? InputError.AddressOutOfRange
            : new ModbusAddress(entered - (int)addressBase);

    /// <summary>The number the user would enter for this address.</summary>
    public int ToEntered(AddressBase addressBase) => Value + (int)addressBase;
}
