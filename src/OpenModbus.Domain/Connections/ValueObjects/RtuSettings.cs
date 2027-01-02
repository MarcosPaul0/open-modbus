namespace OpenModbus.Domain.Connections;

/// <summary>A device on a serial line.</summary>
public sealed record RtuSettings : ConnectionSettings
{
    /// <summary>Nobody answers to 0, which is for all the devices, and the ones after 247 are reserved.</summary>
    public const int MinUnit = 1;
    public const int MaxUnit = 247;

    /// <summary>What a new connection starts with: every address that nobody asked for takes its time on the line.</summary>
    public const int DefaultGap = 10;

    private RtuSettings(SerialLine line, UnitId unit, ResponseTimeout timeout)
        : base(unit, timeout) => Line = line;

    public SerialLine Line { get; }

    /// <summary>Noise may damage any frame, and a port opens with nothing connected to it.</summary>
    public override LinkRules Rules { get; } = new(Repetitions: 2, ProvesDevice: true);

    public static Result<RtuSettings> Create(SerialLine line, UnitId unit, ResponseTimeout timeout) =>
        UnitOf(unit.Value).Error is { } error ? error : new RtuSettings(line, unit, timeout);

    /// <summary>The Unit ID of one device of a serial line.</summary>
    public static Result<UnitId> UnitOf(int value) =>
        value is < MinUnit or > MaxUnit ? InputError.UnitIdOutOfRange : UnitId.Create(value);

    public override bool HasSameTarget(ConnectionSettings other) => other is RtuSettings rtu && rtu.Line == Line;
}
