namespace OpenModbus.Desktop.Localization;

/// <summary>Every text of the interface. A language that misses one does not compile.</summary>
internal abstract class Texts
{
    public abstract string Connection { get; }
    public abstract string Host { get; }
    public abstract string Port { get; }
    public abstract string UnitId { get; }
    public abstract string Timeout { get; }
    public abstract string Connected { get; }
    public abstract string Disconnected { get; }
    public abstract string Disconnect { get; }
    public abstract string HostRequired { get; }
    public abstract string AcceptedRange(int min, int max);

    public abstract string Reading { get; }
    public abstract string Area { get; }
    public abstract string Coils { get; }
    public abstract string DiscreteInputs { get; }
    public abstract string HoldingRegisters { get; }
    public abstract string InputRegisters { get; }
    public abstract string Address { get; }
    public abstract string AddressBase { get; }
    public abstract string BaseZero { get; }
    public abstract string BaseOne { get; }
    public abstract string WillSendAddress(int address);
    public abstract string Quantity { get; }
    public abstract string Read { get; }
    public abstract string NothingRead { get; }

    public abstract string SentAddress { get; }
    public abstract string Value { get; }
    public abstract string Unsigned { get; }
    public abstract string Signed { get; }
    public abstract string Hexadecimal { get; }
    public abstract string Bits { get; }
    public abstract string ReadFailed { get; }

    /// <summary>The code in two hexadecimal digits and the name that the Modbus specification gives it.</summary>
    public abstract string DeviceException(byte code);
}
