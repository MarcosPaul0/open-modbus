namespace OpenModbus.Domain.Connections;

/// <summary>How to reach a device. Each kind of connection has its own.</summary>
public abstract record ConnectionSettings
{
    protected ConnectionSettings(UnitId unit, ResponseTimeout timeout) => (Unit, Timeout) = (unit, timeout);

    public UnitId Unit { get; }

    public ResponseTimeout Timeout { get; }

    public abstract LinkRules Rules { get; }

    /// <summary>Whether an open connection with the other settings also serves these.</summary>
    public abstract bool HasSameTarget(ConnectionSettings other);
}
