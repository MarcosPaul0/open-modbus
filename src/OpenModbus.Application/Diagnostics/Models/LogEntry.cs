using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Notifications;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Diagnostics;

/// <summary>Everything that the log may tell. No entry has a place for a value of a device or for free text.</summary>
public abstract record LogEntry
{
    private LogEntry()
    {
    }

    public sealed record Dropped(ProfileName Connection, ConnectionSettings Server, ConnectionFailure Cause) : LogEntry;

    /// <summary>The first attempt that failed for this reason.</summary>
    public sealed record AttemptFailed(ProfileName Connection, ConnectionSettings Server, ConnectionFailure Reason) : LogEntry;

    /// <param name="Attempts">How many were made. None when something else opened it.</param>
    public sealed record Reopened(ProfileName Connection, ConnectionSettings Server, int Attempts) : LogEntry;

    /// <summary>The connection stays closed.</summary>
    /// <param name="IsByUser">Whether the user left it, and the limit was not reached.</param>
    public sealed record AttemptsEnded(ProfileName Connection, ConnectionSettings Server, int Attempts, bool IsByUser) : LogEntry;

    public sealed record VariableRefused(ProfileName Connection, VariableName Variable, ModbusArea Area, ModbusAddress Address, byte Code) : LogEntry;

    public sealed record VariableRecovered(ProfileName Connection, VariableName Variable, ModbusArea Area, ModbusAddress Address) : LogEntry;

    public sealed record ConfigurationNotRead(StorageFailure Reason) : LogEntry;

    public sealed record ConfigurationNotStored(StorageFailure Reason) : LogEntry;

    /// <summary>The first one that did not reach the user since another did.</summary>
    public sealed record NotificationNotSent(NotificationFailure Reason) : LogEntry;

    /// <summary>An error that nobody foresaw ended the application.</summary>
    /// <param name="Error">Its message must not be written, because it may repeat a value.</param>
    public sealed record Crashed(Exception Error) : LogEntry;
}
