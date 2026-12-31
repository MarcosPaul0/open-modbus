namespace OpenModbus.Domain.Connections;

/// <summary>How to reach a device. Each kind of connection has its own.</summary>
public abstract record ConnectionSettings(UnitId Unit, ResponseTimeout Timeout)
{
    /// <summary>Whether an open connection with the other settings also serves these.</summary>
    public abstract bool HasSameTarget(ConnectionSettings other);
}
