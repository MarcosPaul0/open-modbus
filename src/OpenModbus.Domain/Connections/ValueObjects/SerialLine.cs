namespace OpenModbus.Domain.Connections;

/// <summary>A serial port and how its characters travel. Both ends must use the same settings.</summary>
public sealed record SerialLine(SerialPortName Port, BaudRate Speed, SerialParity Parity, StopBits StopBits)
{
    /// <summary>Modbus RTU sends whole bytes, so nothing else is possible.</summary>
    public const int DataBits = 8;

    private const int FastestWithSilenceInCharacters = 19200;

    // A character also has a bit that starts it.
    private int BitsPerCharacter => 1 + DataBits + (Parity == SerialParity.None ? 0 : 1) + (int)StopBits;

    /// <summary>What separates two frames: 3.5 characters, or a fixed time on a fast line.</summary>
    public TimeSpan Silence => Speed.Value > FastestWithSilenceInCharacters ? TimeSpan.FromMicroseconds(1750) : TimeOf(3.5m);

    /// <summary>Such as 8E1: the data bits, the parity and the stop bits.</summary>
    public string Format => $"{DataBits}{Parity.ToString()[0]}{(int)StopBits}";

    /// <summary>How long that many bytes take on the line.</summary>
    public TimeSpan TimeOf(int bytes) => TimeOf((decimal)bytes);

    private TimeSpan TimeOf(decimal characters) =>
        TimeSpan.FromTicks((long)decimal.Ceiling(characters * BitsPerCharacter * TimeSpan.TicksPerSecond / Speed.Value));
}
