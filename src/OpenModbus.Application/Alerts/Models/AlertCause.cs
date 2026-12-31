using OpenModbus.Application.Connections;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;

namespace OpenModbus.Application.Alerts;

/// <summary>What made an alert trigger.</summary>
public abstract record AlertCause
{
    private AlertCause()
    {
    }

    /// <param name="Joined">How the groups are joined.</param>
    public sealed record Conditions(Joining Joined, IReadOnlyList<GroupSnapshot> Groups) : AlertCause;

    /// <summary>The device stopped answering.</summary>
    /// <param name="Reason">Why the connection dropped.</param>
    /// <param name="Settings">What the reason is about.</param>
    /// <param name="Gone">For how long there was no communication when this triggered.</param>
    public sealed record Loss(ConnectionFailure Reason, ConnectionSettings Settings, TimeSpan Gone) : AlertCause;

    /// <summary>The device answered again, after a loss with that reason.</summary>
    public sealed record Return(ConnectionFailure Reason, ConnectionSettings Settings, TimeSpan Gone) : AlertCause;
}
