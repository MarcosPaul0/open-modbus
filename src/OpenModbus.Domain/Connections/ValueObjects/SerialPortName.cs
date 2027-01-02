namespace OpenModbus.Domain.Connections;

/// <summary>The name that the operating system gives to a serial port, such as COM3 or /dev/ttyUSB0.</summary>
public sealed record SerialPortName
{
    private SerialPortName(string value) => Value = value;

    public string Value { get; }

    public static Result<SerialPortName> Create(string? entered) =>
        string.IsNullOrWhiteSpace(entered) ? InputError.SerialPortRequired : new SerialPortName(entered.Trim());
}
