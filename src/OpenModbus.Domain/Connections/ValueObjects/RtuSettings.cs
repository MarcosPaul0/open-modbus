namespace OpenModbus.Domain.Connections;

/// <summary>A device on a serial line.</summary>
public sealed record RtuSettings : ConnectionSettings
{
    /// <summary>Nobody answers to 0, which is for all the devices, and the ones after 247 are reserved.</summary>
    public const int MinUnit = 1;
    public const int MaxUnit = 247;

    private RtuSettings(SerialLine line, UnitId unit, ResponseTimeout timeout)
        : base(unit, timeout) => Line = line;

    public SerialLine Line { get; }

    /// <summary>Noise may damage any frame, and a port opens with nothing connected to it.</summary>
    public override LinkRules Rules { get; } = new(Repetitions: 2, ProvesDevice: true);

    public static Result<RtuSettings> Create(SerialLine line, UnitId unit, ResponseTimeout timeout) =>
        unit.Value is < MinUnit or > MaxUnit ? InputError.UnitIdOutOfRange : new RtuSettings(line, unit, timeout);

    public override bool HasSameTarget(ConnectionSettings other) => other is RtuSettings rtu && rtu.Line == Line;
}
