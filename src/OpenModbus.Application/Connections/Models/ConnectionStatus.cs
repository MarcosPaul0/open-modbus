using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Connections;

/// <summary>What the user should know about the connection on screen.</summary>
public abstract record ConnectionStatus
{
    private ConnectionStatus()
    {
    }

    public sealed record Connected : ConnectionStatus;

    /// <param name="Cause">Why the connection dropped.</param>
    /// <param name="LastFailure">Why the last attempt failed, or null before the first one.</param>
    /// <param name="Attempt">The one that comes next or that is running, counted from 1.</param>
    /// <param name="SecondsLeft">Until the attempt, or null while it is running.</param>
    public sealed record Reconnecting(ConnectionFailure Cause, ConnectionFailure? LastFailure, int Attempt, int? SecondsLeft) : ConnectionStatus;

    /// <summary>Every attempt failed, and only the user can start others.</summary>
    public sealed record Disconnected(ConnectionFailure Cause, ConnectionFailure LastFailure, int Attempts) : ConnectionStatus;
}
